#nullable enable
using System.Collections.Generic;
using Survival.Domain.Roster;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival.Unity
{
    /// <summary>
    /// Review scene for the battle deaths (<see cref="BattleDeath"/>, Derek 2026-12-05: "a new scene where its just a repeat
    /// of each character dieing"). Derek 2026-12-09: "show ONLY ONE fighter at a time": one fighter, built and sized the way
    /// <see cref="LockedBattleDemo"/> builds it, stands at rest, plays its death and holds the lie. Every fighter of the
    /// battle roster and its extras (Vorgath, Seraphine) is in the cycle except the six approved deaths, 10 in all.
    /// Buttons along the bottom: "Next" removes this fighter and loads the next (wrapping round), "Reset" replays this
    /// fighter's death from rest. The name and number are on screen. Keys: R / Space reset, D / Tab / Right next, Left previous.
    /// Mouse (Derek 2026-12-08, "like the battle scene"): the battle camera's controls, see the mouse camera section below.
    /// The camera frames each fighter as it loads; F frames the current one again.
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class DeathShowcase : MonoBehaviour
    {
        private const float RestSeconds = 1.0f;
        private const float CameraPitchDegrees = 16f;
        private const float DefaultYawDegrees = 35f;
        /// <summary>Seconds into the death at which the body's size is logged once (Editor.log evidence of a sane lie).</summary>
        private const float LogBodyAtDeathSeconds = 3f;

        private readonly List<LockedBattleFighter> _cast = new List<LockedBattleFighter>();
        private int _index;
        private float _clock;
        private bool _dying;
        private bool _hasDeath;
        private float _yaw = DefaultYawDegrees;

        private Camera? _cam;
        private Transform? _slot;
        private Transform? _host;
        private LockedBattleGrounding? _ground;
        private System.Func<string, bool> _play = _ => false;
        private float _frameSize = 2f;
        private string _status = string.Empty;
        private bool _outlier;
        private bool _bodyLogged;
        private GUIStyle? _buttonStyle;

        private void Start()
        {
            _cast.AddRange(LockedBattleRoster.All);
            _cast.AddRange(LockedBattleRoster.Extras);
            // Derek 2026-12-09/14: Oakenshield, Blightroot, Malzareth, Kaelen, Emberfang, Nightfang and Lyra deaths are approved and live in the battle scene,
            // so they are out of this test scene.
            _cast.RemoveAll(f => f.Name == FighterNames.Oakenshield || f.Name == FighterNames.Blightroot
                || f.Name == FighterNames.Malzareth || f.Name == FighterNames.Kaelen
                || f.Name == FighterNames.Emberfang || f.Name == FighterNames.Nightfang
                || f.Name == FighterNames.Lyra);

            var camGo = new GameObject("DeathShowcaseCamera") { tag = "MainCamera" };
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = LockedBattleGround.Horizon;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 400f;
            _cam.fieldOfView = 40f;
            BuildLights();
            LockedBattleGround.Build(transform);
            Show(0);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                {
                    Restart();
                }

                if (kb.dKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                {
                    Show(_index + 1);
                }
                else if (kb.leftArrowKey.wasPressedThisFrame)
                {
                    Show(_index - 1);
                }

                if (kb.fKey.wasPressedThisFrame)
                {
                    Reframe();
                }
            }

            ReadViewInput();

            _clock += Time.deltaTime;
            if (!_dying && _clock >= RestSeconds)
            {
                _dying = true;
                _hasDeath = Play(BattleDeath.PoseName);
                _clock = 0f;
                if (!_hasDeath)
                {
                    Debug.LogWarning("Death showcase: " + Current.Name + " has no death clip.");
                }
            }
        }

        private void LateUpdate()
        {
            // As the battle does every frame: the lowest body-skin point on the ground, the host only.
            if (_slot != null)
            {
                _ground?.Plant(_slot.position.y);
                CheckBody();
            }

            PlaceCamera();
        }

        /// <summary>
        /// Never moves a body. If the fighter's skins grow far beyond its frame (a clip or pose the rig cannot play, for
        /// example a unit-scale mismatch), say so once in the log with the numbers. Also logs the body size once, a few
        /// seconds into the death, so the lie can be checked from the log.
        /// </summary>
        private void CheckBody()
        {
            if (_host == null || _slot == null || !TryBodyBounds(_host, out var b))
            {
                return;
            }

            if (!_outlier && IsOutlier(b, _slot.position))
            {
                _outlier = true;
                Debug.LogError("Death showcase: " + Current.Name + " is out of its frame (body " + b.size.ToString("0.0") + " m at " + b.center.ToString("0.0")
                    + ", slot " + _slot.position.ToString("0.0") + "). OUTLIER. Check that its death clip uses the rig's units and scale.");
            }

            if (_dying && !_bodyLogged && _clock >= LogBodyAtDeathSeconds)
            {
                _bodyLogged = true;
                Debug.Log("Death showcase: " + Current.Name + " body " + b.size.ToString("0.00") + " m at " + b.center.ToString("0.00")
                    + " (standing frame " + _frameSize.ToString("0.00") + " m)" + (_outlier ? " OUTLIER" : string.Empty));
            }
        }

        /// <summary>True when a bound is far larger than any fighter, or centred far from its slot.</summary>
        private bool IsOutlier(Bounds b, Vector3 slot)
        {
            var limit = Mathf.Max(_frameSize * 3f, 6f);
            var dx = b.center.x - slot.x;
            var dz = b.center.z - slot.z;
            return b.size.x > limit || b.size.z > limit || b.size.y > limit || (dx * dx) + (dz * dz) > limit * limit || b.center.y > limit;
        }

        private static bool TryBodyBounds(Transform host, out Bounds bounds)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            var seeded = false;
            foreach (var r in host.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!r.enabled || r.sharedMesh == null)
                {
                    continue;
                }

                if (!seeded)
                {
                    bounds = r.bounds;
                    seeded = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            return seeded;
        }

        private LockedBattleFighter Current => _cast[_index];

        /// <summary>Reset: this fighter back to rest; its death plays again after a second.</summary>
        private void Restart()
        {
            Play(Current.RestPoseName);
            _dying = false;
            _clock = 0f;
            _bodyLogged = false;
        }

        private bool Play(string pose)
        {
            var ok = _play(pose);
            _ground?.Refresh();
            return ok;
        }

        private void ClearSingle()
        {
            if (_slot != null)
            {
                _slot.gameObject.SetActive(false);
                Destroy(_slot.gameObject);
            }

            _slot = null;
            _host = null;
            _ground = null;
            _play = _ => false;
        }

        /// <summary>Next: drop the current fighter, build the one at <paramref name="index"/> (wrapping), frame the camera on it.</summary>
        private void Show(int index)
        {
            _index = ((index % _cast.Count) + _cast.Count) % _cast.Count;
            ClearSingle();
            _outlier = false;
            _bodyLogged = false;
            Reframe();
            var data = Current;
            var slot = new GameObject(data.Name + "Slot").transform;
            slot.SetParent(transform, false);
            var host = new GameObject(data.Name + "Actor").transform;
            host.SetParent(slot, false);
            _slot = slot;
            _host = host;
            if (!Build(data, host, out var bounds))
            {
                _status = data.Name + " did not build.";
                Debug.LogError("Death showcase: " + _status);
                _dying = true;
                _hasDeath = false;
                _clock = 0f;
                return;
            }

            // Sized as in the battle (design height), without the battle-only dragon scale, feet on the ground.
            var height = bounds.size.y;
            var scale = height > 1e-4f ? data.DesignHeightMetres / height : 1f;
            host.localScale = Vector3.one * scale;
            host.localPosition = new Vector3(0f, -bounds.min.y * scale, 0f);
            _ground = new LockedBattleGrounding(host);
            LockedBattleGround.AddContactShadow(slot, bounds.size.x * scale, bounds.size.z * scale);
            // Frame the standing body and the length it lies at.
            _frameSize = Mathf.Max(data.DesignHeightMetres, Mathf.Max(bounds.size.x, bounds.size.z) * scale, 1.2f);
            _status = data.Name;
            Restart();
            Debug.Log("Death showcase: " + data.Name + " (" + (_index + 1) + "/" + _cast.Count + ") loaded, standing " + (bounds.size * scale).ToString("0.00") + " m.");
        }

        private void PlaceCamera()
        {
            if (_cam == null)
            {
                return;
            }

            var distance = (_frameSize * 1.9f) + 1.5f;
            var look = new Vector3(0f, _frameSize * 0.32f, 0f);
            _panField = new Bounds(look, new Vector3(_frameSize * 2f, _frameSize, _frameSize * 2f));
            ApplyView(look, distance, 0f, Mathf.Min(Time.unscaledDeltaTime, MaxStepSeconds));
        }

        /// <summary>The actor of one fighter, as <see cref="LockedBattleDemo"/> spawns it. Bounds are in the host frame.</summary>
        private bool Build(LockedBattleFighter data, Transform host, out Bounds bounds)
        {
            return Build(data, host, out bounds, out _play);
        }

        /// <summary>As <see cref="Build(LockedBattleFighter, Transform, out Bounds)"/>, giving back this actor's pose player.</summary>
        private bool Build(LockedBattleFighter data, Transform host, out Bounds bounds, out System.Func<string, bool> play)
        {
            play = _ => false;
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            switch (data.Name)
            {
                case FighterNames.Emberfang:
                {
                    var actor = host.gameObject.AddComponent<EmberfangActor>();
                    actor.Build();
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Vorgath:
                {
                    var actor = host.gameObject.AddComponent<VorgathActor>();
                    actor.Build();
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Seraphine:
                case FighterNames.Kaelen:
                case FighterNames.Malzareth:
                {
                    var actor = host.gameObject.AddComponent<NewCharActor>();
                    actor.Build(data.Name);
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Ironhowl:
                {
                    var actor = host.gameObject.AddComponent<IronhowlActor>();
                    actor.Build();
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.SirAldric:
                {
                    var reflections = RenderSettings.reflectionIntensity;
                    var ambientIntensity = RenderSettings.ambientIntensity;
                    var actor = host.gameObject.AddComponent<SirAldricMeshyAnimateActor>();
                    actor.Build();
                    RenderSettings.reflectionIntensity = reflections;
                    RenderSettings.ambientIntensity = ambientIntensity;
                    DestroyNamed("AldricKeyLight");
                    DestroyNamed("AldricFillLight");
                    if (!actor.Built)
                    {
                        return false;
                    }

                    actor.PlayBattlePose(SirAldricBattlePoses.Walk);
                    bounds = MeasureVisibleBounds(host);
                    actor.PlayBattlePose(SirAldricBattlePoses.Rest);
                    play = actor.PlayBattlePose;
                    return bounds.size.y > 1e-3f;
                }

                case FighterNames.Blightroot:
                {
                    var pivot = new GameObject("BlightrootPivot");
                    pivot.transform.SetParent(host, false);
                    var actor = pivot.AddComponent<BlightrootActor>();
                    actor.Build();
                    if (!actor.Built || !actor.PlayBattlePose(BlightrootBattlePoses.Rest))
                    {
                        return false;
                    }

                    actor.FaceWalkForward();
                    bounds = MeasureVisibleBounds(host);
                    play = actor.PlayBattlePose;
                    return bounds.size.y > 1e-3f;
                }

                case FighterNames.Rowan:
                {
                    var actor = host.gameObject.AddComponent<RowanActor>();
                    actor.Build();
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Bonequill:
                {
                    var actor = host.gameObject.AddComponent<BonequillActor>();
                    actor.Build();
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                default:
                {
                    if (!BlenderRigCast.TryFind(data.Name, out var cast))
                    {
                        return false;
                    }

                    var actor = host.gameObject.AddComponent<BlenderRigActor>();
                    actor.Build(cast);
                    play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }
            }
        }

        private static Bounds MeasureVisibleBounds(Transform host)
        {
            var seeded = false;
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in host.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)))
                {
                    continue;
                }

                var b = r.bounds;
                var min = host.InverseTransformPoint(b.min);
                var max = host.InverseTransformPoint(b.max);
                var local = new Bounds((min + max) * 0.5f, Vector3.zero);
                local.Encapsulate(min);
                local.Encapsulate(max);
                if (!seeded)
                {
                    bounds = local;
                    seeded = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }

            return bounds;
        }

        private void BuildLights()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.4f, 0.42f, 1f);
            var key = new GameObject("DeathShowcaseKeyLight").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.15f;
            key.color = new Color(1f, 0.96f, 0.88f, 1f);
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            key.transform.SetParent(transform, true);
            var fill = new GameObject("DeathShowcaseFillLight").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.45f;
            fill.color = new Color(0.68f, 0.74f, 0.88f, 1f);
            fill.transform.rotation = Quaternion.Euler(18f, -24f, 0f);
            fill.transform.SetParent(transform, true);
        }

        private static void DestroyNamed(string name)
        {
            var go = GameObject.Find(name);
            if (go != null)
            {
                go.SetActive(false);
                Destroy(go);
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Mouse camera, as the battle camera (LockedBattleCamera, also used by the NewCharsPreview scene): left- or
        // right-drag orbits around the centre, the scroll wheel (or a trackpad's two-finger scroll) zooms, middle-drag or
        // Shift + left-drag pans across the ground. Same speeds, scroll-notch reading and easing. The auto-frame only sets
        // the distance until the user moves the view; after that the user's zoom, angle and centre stay, also across Reset.
        // Next frames the new fighter fresh, and F frames the current one again.
        // ---------------------------------------------------------------------------------------------------------------

        private const float MinPitchDegrees = 5f;
        private const float MaxPitchDegrees = 85f;
        /// <summary>Closest zoom: near enough to fill the screen with one fighter's head and shoulders.</summary>
        private const float MinDistanceMetres = 0.6f;
        /// <summary>Farthest zoom as a multiple of the auto-frame distance.</summary>
        private const float MaxDistanceFactor = 2.5f;
        private const float MinEyeHeightMetres = 0.3f;
        private const float PanMarginMetres = 3f;
        private const float OrbitDegreesPerPixel = 0.25f;
        private const float ZoomPerNotch = 0.9f;
        private const float SmoothPerSecond = 15f;
        private const float MaxStepSeconds = 0.05f;
        private const float MaxDragPixelsPerFrame = 120f;
        private const float MaxNotchesPerFrame = 2f;

        private float _pitch = CameraPitchDegrees;
        private float _distance = 10f;
        private float _fitDistance = 10f;
        private Vector3 _pivot;
        private Bounds _panField = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(6f, 2f, 6f));
        private bool _userMovedView;
        private bool _orbiting;
        private bool _panning;
        private bool _shiftPanning;
        private bool _viewSet;
        private float _viewYaw;
        private float _viewPitch;
        private float _viewDistance = 10f;
        private Vector3 _viewPivot;

        /// <summary>The two on-screen buttons, along the bottom (GUI coordinates, y down).</summary>
        private static Rect ResetButtonRect => new Rect((Screen.width * 0.5f) - 230f, Screen.height - 96f, 210f, 70f);
        private static Rect NextButtonRect => new Rect((Screen.width * 0.5f) + 20f, Screen.height - 96f, 210f, 70f);

        /// <summary>
        /// Mouse this frame: orbit drag (left or right button), pan drag (middle, or Shift + left) in pixels, scroll in
        /// notches (positive zooms in). A drag that starts over the on-screen buttons is ignored, and so is a scroll there.
        /// </summary>
        private void ReadViewInput()
        {
            var orbitDrag = Vector2.zero;
            var panDrag = Vector2.zero;
            var notches = 0f;
            var mouse = Mouse.current;
            if (mouse != null && mouse.enabled)
            {
                var kb = Keyboard.current;
                var shift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
                var leftHeld = mouse.leftButton.isPressed;
                var rightHeld = mouse.rightButton.isPressed;
                var middleHeld = mouse.middleButton.isPressed;
                var pressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
                              || mouse.middleButton.wasPressedThisFrame;
                var overButtons = OverButtons(mouse.position.ReadValue());
                TrackDrag(leftHeld, rightHeld, middleHeld, shift, pressed, overButtons);
                // The press frame's motion happened before the drag began; using it snapped the orbit.
                var delta = pressed ? Vector2.zero : Vector2.ClampMagnitude(mouse.delta.ReadValue(), MaxDragPixelsPerFrame);
                if (_orbiting)
                {
                    orbitDrag = delta;
                }
                else if (_panning)
                {
                    panDrag = delta;
                }

                if (!overButtons)
                {
                    notches = LockedBattleCamera.ScrollNotches(mouse.scroll.ReadValue().y);
                }
            }

            if (orbitDrag.sqrMagnitude > 0f)
            {
                _yaw += orbitDrag.x * OrbitDegreesPerPixel;
                _pitch -= orbitDrag.y * OrbitDegreesPerPixel;
                _userMovedView = true;
            }

            if (panDrag.sqrMagnitude > 0f)
            {
                Pan(panDrag);
                _userMovedView = true;
            }

            notches = Mathf.Clamp(notches, -MaxNotchesPerFrame, MaxNotchesPerFrame);
            if (Mathf.Abs(notches) > 1e-4f)
            {
                _distance *= Mathf.Pow(ZoomPerNotch, notches);
                _userMovedView = true;
            }
        }

        /// <summary>
        /// Starts a drag on a fresh press away from the buttons; ends it on release. Left or right orbits, middle pans, and a
        /// left press with Shift held pans (trackpads without a middle button); that pan lasts while left stays down.
        /// </summary>
        private void TrackDrag(bool leftHeld, bool rightHeld, bool middleHeld, bool shift, bool pressed, bool overButtons)
        {
            if (pressed && !overButtons)
            {
                _shiftPanning = shift && leftHeld && !rightHeld;
                _orbiting = !_shiftPanning && (leftHeld || rightHeld);
                _panning = _shiftPanning || (!_orbiting && middleHeld);
            }

            if (!(leftHeld || rightHeld))
            {
                _orbiting = false;
            }

            if (!(middleHeld || (_shiftPanning && leftHeld)))
            {
                _panning = false;
                _shiftPanning = false;
            }
        }

        /// <summary>Screen point (y up) over either on-screen button (GUI rects, y down).</summary>
        private static bool OverButtons(Vector2 screen)
        {
            var gui = new Vector2(screen.x, Screen.height - screen.y);
            return ResetButtonRect.Contains(gui) || NextButtonRect.Contains(gui);
        }

        /// <summary>Slides the orbit centre across the ground plane, a screen pixel to a world pixel at the centre's depth.</summary>
        private void Pan(Vector2 pixels)
        {
            if (_cam == null)
            {
                return;
            }

            var screenHeight = Mathf.Max(Screen.height, 1);
            var metresPerPixel = 2f * _distance * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / screenHeight;
            var metres = -pixels * metresPerPixel;
            var flatRight = _cam.transform.right;
            flatRight.y = 0f;
            var flatForward = _cam.transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 1e-6f)
            {
                flatForward = _cam.transform.up;
                flatForward.y = 0f;
            }

            if (flatRight.sqrMagnitude < 1e-6f || flatForward.sqrMagnitude < 1e-6f)
            {
                return;
            }

            _pivot += (flatRight.normalized * metres.x) + (flatForward.normalized * metres.y);
        }

        /// <summary>Back to the default framing of the current fighter, from the default side (also on every load).</summary>
        private void Reframe()
        {
            _userMovedView = false;
            _yaw = DefaultYawDegrees;
            _pitch = CameraPitchDegrees;
            _viewSet = false;
        }

        /// <summary>
        /// Clamps the target orbit (pitch, zoom, pan within the field plus a margin), eases the view toward it, and places
        /// the eye on the orbit around the centre. <paramref name="fitTarget"/> and <paramref name="fitDistance"/> are the
        /// auto-frame; they are used until the user moves the view.
        /// </summary>
        private void ApplyView(Vector3 fitTarget, float fitDistance, float eyeLift, float dt)
        {
            if (_cam == null)
            {
                return;
            }

            _fitDistance = fitDistance;
            if (!_userMovedView)
            {
                _pivot = fitTarget;
                _distance = fitDistance;
            }

            if (float.IsNaN(_yaw) || float.IsInfinity(_yaw))
            {
                _yaw = 0f;
            }

            if (float.IsNaN(_pitch) || float.IsInfinity(_pitch))
            {
                _pitch = CameraPitchDegrees;
            }

            _yaw = Mathf.Repeat(_yaw, 360f);
            _pitch = Mathf.Clamp(_pitch, MinPitchDegrees, MaxPitchDegrees);
            var maxDistance = Mathf.Max(MinDistanceMetres * 2f, _fitDistance * MaxDistanceFactor);
            _distance = Mathf.Clamp(float.IsNaN(_distance) ? fitDistance : _distance, MinDistanceMetres, maxDistance);
            var lo = _panField.min - new Vector3(PanMarginMetres, 0f, PanMarginMetres);
            var hi = _panField.max + new Vector3(PanMarginMetres, 0f, PanMarginMetres);
            _pivot = new Vector3(Mathf.Clamp(_pivot.x, lo.x, hi.x), _pivot.y, Mathf.Clamp(_pivot.z, lo.z, hi.z));

            if (!_viewSet || dt <= 0f)
            {
                _viewYaw = _yaw;
                _viewPitch = _pitch;
                _viewDistance = _distance;
                _viewPivot = _pivot;
                _viewSet = true;
            }
            else
            {
                var k = 1f - Mathf.Exp(-SmoothPerSecond * dt);
                _viewYaw = Mathf.Repeat(Mathf.LerpAngle(_viewYaw, _yaw, k), 360f);
                _viewPitch = Mathf.Lerp(_viewPitch, _pitch, k);
                _viewDistance = Mathf.Lerp(_viewDistance, _distance, k);
                _viewPivot = Vector3.Lerp(_viewPivot, _pivot, k);
            }

            var rot = Quaternion.Euler(_viewPitch, _viewYaw + 180f, 0f);
            var forward = rot * Vector3.forward;
            var eye = _viewPivot - (forward * _viewDistance) + ((rot * Vector3.up) * (_viewDistance * eyeLift));
            if (eye.y < MinEyeHeightMetres)
            {
                eye.y = MinEyeHeightMetres;
            }

            _cam.transform.SetPositionAndRotation(eye, rot);
        }

        private void OnGUI()
        {
            var title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            var small = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            small.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            var phase = !_dying ? "rest" : _hasDeath ? "dying" : "no death clip";
            var name = _cast.Count > 0 ? Current.Name : string.Empty;
            GUI.Label(new Rect(20, 16, 1000, 48), name + "   (" + (_index + 1) + " / " + _cast.Count + ", " + phase + ")", title);
            GUI.Label(new Rect(20, 64, 1600, 24), "Mouse: drag to rotate    wheel / two-finger scroll: zoom    middle-drag or Shift + drag: pan    F: frame        Keys:  R / Space: reset    D / Tab: next", small);
            if (!string.IsNullOrEmpty(_status) && !_status.Equals(name, System.StringComparison.Ordinal))
            {
                GUI.Label(new Rect(20, 90, 1000, 24), _status, small);
            }

            _buttonStyle ??= new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold };
            if (GUI.Button(ResetButtonRect, "Reset", _buttonStyle))
            {
                Restart();
            }

            if (GUI.Button(NextButtonRect, "Next", _buttonStyle))
            {
                Show(_index + 1);
            }
        }
    }
}
