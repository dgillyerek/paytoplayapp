#nullable enable
using System.Collections.Generic;
using Survival.Domain.Roster;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival.Unity
{
    /// <summary>
    /// Review scene for the battle deaths (<see cref="BattleDeath"/>, Derek 2026-12-05: "a new scene where its just a repeat
    /// of each character dieing"). One fighter at a time, built and sized the way <see cref="LockedBattleDemo"/> builds it,
    /// stands at rest, plays its death, holds the lie, and the next one comes on. Every fighter of the battle roster and
    /// its extras (Vorgath, Seraphine, Kaelen, Malzareth) is in the loop.
    /// Keys: Right / Left next and previous, Space replays the current death, P pauses the loop on the current fighter,
    /// A / D turn the camera around the body.
    /// </summary>
    public sealed class DeathShowcase : MonoBehaviour
    {
        private const float RestSeconds = 1.0f;
        private const float DeathSeconds = 6.0f;
        private const float CameraPitchDegrees = 16f;

        private readonly List<LockedBattleFighter> _cast = new List<LockedBattleFighter>();
        private int _index;
        private float _clock;
        private bool _dying;
        private bool _hasDeath;
        private bool _paused;
        private float _yaw = 35f;

        private Camera? _cam;
        private Transform? _slot;
        private Transform? _host;
        private LockedBattleGrounding? _ground;
        private System.Func<string, bool> _play = _ => false;
        private float _frameSize = 2f;
        private string _status = string.Empty;

        private void Start()
        {
            _cast.AddRange(LockedBattleRoster.All);
            _cast.AddRange(LockedBattleRoster.Extras);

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
                if (kb.rightArrowKey.wasPressedThisFrame)
                {
                    Show(_index + 1);
                }
                else if (kb.leftArrowKey.wasPressedThisFrame)
                {
                    Show(_index - 1);
                }
                else if (kb.spaceKey.wasPressedThisFrame)
                {
                    Restart();
                }

                if (kb.pKey.wasPressedThisFrame)
                {
                    _paused = !_paused;
                }

                if (kb.aKey.isPressed)
                {
                    _yaw -= 70f * Time.unscaledDeltaTime;
                }

                if (kb.dKey.isPressed)
                {
                    _yaw += 70f * Time.unscaledDeltaTime;
                }
            }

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
            else if (_dying && _clock >= (_hasDeath ? DeathSeconds : 1.5f))
            {
                if (_paused)
                {
                    Restart();
                }
                else
                {
                    Show(_index + 1);
                }
            }
        }

        private void LateUpdate()
        {
            // As the battle does every frame: the lowest body-skin point on the ground, the host only.
            if (_slot != null)
            {
                _ground?.Plant(_slot.position.y);
            }

            PlaceCamera();
        }

        private LockedBattleFighter Current => _cast[_index];

        private void Restart()
        {
            Play(Current.RestPoseName);
            _dying = false;
            _clock = 0f;
        }

        private bool Play(string pose)
        {
            var ok = _play(pose);
            _ground?.Refresh();
            return ok;
        }

        private void Show(int index)
        {
            _index = ((index % _cast.Count) + _cast.Count) % _cast.Count;
            if (_slot != null)
            {
                Destroy(_slot.gameObject);
            }

            _slot = null;
            _host = null;
            _ground = null;
            _play = _ => false;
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
        }

        private void PlaceCamera()
        {
            if (_cam == null)
            {
                return;
            }

            var distance = (_frameSize * 1.9f) + 1.5f;
            var look = new Vector3(0f, _frameSize * 0.32f, 0f);
            var dir = Quaternion.Euler(CameraPitchDegrees, _yaw + 180f, 0f) * Vector3.forward;
            _cam.transform.position = look - (dir * distance);
            _cam.transform.LookAt(look);
        }

        /// <summary>The actor of one fighter, as <see cref="LockedBattleDemo"/> spawns it. Bounds are in the host frame.</summary>
        private bool Build(LockedBattleFighter data, Transform host, out Bounds bounds)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            switch (data.Name)
            {
                case FighterNames.Emberfang:
                {
                    var actor = host.gameObject.AddComponent<EmberfangActor>();
                    actor.Build();
                    _play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Vorgath:
                {
                    var actor = host.gameObject.AddComponent<VorgathActor>();
                    actor.Build();
                    _play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Seraphine:
                case FighterNames.Kaelen:
                case FighterNames.Malzareth:
                {
                    var actor = host.gameObject.AddComponent<NewCharActor>();
                    actor.Build(data.Name);
                    _play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Ironhowl:
                {
                    var actor = host.gameObject.AddComponent<IronhowlActor>();
                    actor.Build();
                    _play = actor.PlayPose;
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
                    _play = actor.PlayBattlePose;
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
                    _play = actor.PlayBattlePose;
                    return bounds.size.y > 1e-3f;
                }

                case FighterNames.Rowan:
                {
                    var actor = host.gameObject.AddComponent<RowanActor>();
                    actor.Build();
                    _play = actor.PlayPose;
                    bounds = actor.VisibleBounds;
                    return actor.Built;
                }

                case FighterNames.Bonequill:
                {
                    var actor = host.gameObject.AddComponent<BonequillActor>();
                    actor.Build();
                    _play = actor.PlayPose;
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
                    _play = actor.PlayPose;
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

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            var small = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            small.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            var phase = !_dying ? "rest" : _hasDeath ? "dying" : "no death clip";
            GUI.Label(new Rect(20, 16, 900, 40), (_index + 1) + " / " + _cast.Count + "   " + _status + "   (" + phase + ")" + (_paused ? "   [paused on this one]" : string.Empty), style);
            GUI.Label(new Rect(20, 56, 900, 24), "Right / Left: next, previous    Space: replay    P: stay on this one    A / D: turn camera", small);
        }
    }
}
