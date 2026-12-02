#nullable enable
using System.Collections.Generic;
using System.IO;
using Survival.Domain.Roster;
using Survival.Domain.Runner;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival.Unity
{
    /// <summary>
    /// Review-only scene (Derek 2026-12-02: "a basic scene with blightroot walk and throw exactly like it would be in the
    /// runner so I can see it isolated"). One Blightroot walks down a bare road toward a stand-in hero that walks up it at
    /// Level 1's pace, and throws his rock when the runner would.
    /// Same pieces as the runner, not copies: the rig is <see cref="RunnerRig.Spawn"/> at the unit's runner scale; the
    /// numbers come from runner_levels.json; the take is <see cref="RunnerAttackTiming.FoePlanFor"/>, started and paced the
    /// way RunnerRun.FoeAttacks does it (ahead of the shot by its release, sped to land it on the shot); the body follows
    /// <see cref="RunnerWalkingShooterFoes.BodyFor"/> as RunnerLevelView.AnimateFoes does; the rock leaves the left claw
    /// (<see cref="RunnerRig.NamedHandPoint"/>) on this frame's pose and flies one straight line to the target (as
    /// RunnerLevelView.StraightFrom), aimed with RunnerRun.FoeAim and dressed with the runner's
    /// rock mesh, scale, tumble and dust wake (RunnerLevelView.DressBlightrootRock).
    /// Not here: other foes, the squad's fire (he never dies), barriers, the road art and the HUD.
    /// Keys: Space pause, R restart, C camera (runner / side / close), [ and ] slow-mo, H hide the stand-in.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class BlightrootRunnerPreview : MonoBehaviour
    {
        private const string UnitId = "blightroot";

        /// <summary>Where he appears ahead of the stand-in (m): a few seconds of walk before he is in throwing range.</summary>
        [SerializeField] private float startAhead = 32f;

        /// <summary>The stand-in walks up the road at the level's pace, as the squad does (off: it stands still).</summary>
        [SerializeField] private bool squadWalks = true;

        private RunnerUnitDef? _unit;
        private RunnerAttackPlan _plan;
        private float _roadSpeed;
        private float _targetRadius = 0.45f;

        private RunnerRig? _rig;
        private Transform? _target;
        private Camera? _cam;
        private int _camMode;
        private bool _paused;
        private float _timeScale = 1f;

        // Sim state, as RunnerFoe carries it.
        private float _foeX;
        private float _foeZ;
        private float _heroZ;
        private float _cooldown;
        private float _sinceAttack;
        private float _takeAge;
        private float _takeClock;
        private float _takeSpeed;
        private float _takeRelease;
        private bool _inTake;
        private float _lastSlack;
        private int _throws;
        private string _last = "";

        private readonly List<Rock> _rocks = new List<Rock>();
        private readonly Stack<Rock> _spare = new Stack<Rock>();

        private sealed class Rock
        {
            public Transform Root = null!;
            public TrailRenderer Trail = null!;
            public float X;
            public float Z;
            public float DX;
            public float DZ;
            public float Left;
            public Vector3 Launch;
            public float LaunchLeft;
            public bool Seat;
            public Vector3 FlightAt;
            public Vector3 Start;
            public float Aim = 1f;
            public Vector3 Spin;
        }

        private void Start()
        {
            RunnerCatalog catalog;
            try
            {
                var path = Path.Combine(SurvivalBootstrap.ResolveCatalogDir(), RunnerCatalog.FileName);
                catalog = RunnerCatalog.Parse(PlayerAssets.ReadAllText(path));
            }
            catch (System.Exception ex)
            {
                Debug.LogError("Blightroot preview: could not read " + RunnerCatalog.FileName + ". " + ex.Message);
                return;
            }

            if (!catalog.Units.TryGetValue(UnitId, out var unit))
            {
                Debug.LogError("Blightroot preview: no '" + UnitId + "' unit in " + RunnerCatalog.FileName + ".");
                return;
            }

            _unit = unit;
            _plan = RunnerAttackTiming.FoePlanFor(unit);
            _roadSpeed = catalog.First.Speed;
            if (catalog.Units.TryGetValue("lyra", out var lead))
            {
                _targetRadius = lead.Radius;
            }

            // As the runner: the scene owns the lights, so the rig adds none of its own.
            ActorSceneLights.Suppressed = true;
            BuildLights();
            BuildGround();
            BuildCamera();
            BuildStandIn();

            _rig = RunnerRig.Spawn(unit.Roster, transform, "Foe_" + UnitId, unit.Scale);
            if (_rig == null)
            {
                Debug.LogError("Blightroot preview: the runner rig did not build.");
                return;
            }

            Restart();
            Debug.Log("Blightroot preview: hp " + unit.Hp + ", damage " + unit.Damage + ", cycle " + unit.Cycle + " s, range " + unit.Range
                + " m, shot " + unit.ShotSpeed + " m/s, walk " + unit.Speed + " m/s, scale " + unit.Scale + "; take x" + _plan.Speed.ToString("0.00")
                + ", release " + _plan.Release.ToString("0.00") + " s into the take; road " + _roadSpeed + " m/s.");
        }

        private void OnDestroy()
        {
            ActorSceneLights.Suppressed = false;
        }

        private void Restart()
        {
            if (_rig == null)
            {
                return;
            }

            _heroZ = 0f;
            _foeX = 0f;
            _foeZ = startAhead;
            // A freshly spawned foe starts with its cooldown up (RunnerFoe), so its first throw is paced by the approach.
            _cooldown = 0f;
            _sinceAttack = 999f;
            _takeAge = 999f;
            _takeClock = 0f;
            _inTake = false;
            _lastSlack = float.NaN;
            _throws = 0;
            _last = "walking in";
            foreach (var t in _rocks)
            {
                Park(t);
            }

            _rocks.Clear();
            _rig.Slot.position = new Vector3(_foeX, 0f, _foeZ);
            _rig.Slot.rotation = Quaternion.Euler(0f, 180f, 0f);
            _rig.Walk();
            Place();
        }

        private void Update()
        {
            Keys();
            Time.timeScale = _paused ? 0f : _timeScale;
            if (_unit == null || _rig == null || _paused)
            {
                return;
            }

            var dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // ---- sim (RunnerRun.MoveFoes / FoeAttacks, one foe, one target) ----
            if (squadWalks)
            {
                _heroZ += _roadSpeed * dt;
            }

            var walking = false;
            var dist = Mathf.Abs(_foeZ - _heroZ);
            if (dist > _unit.Radius + _targetRadius)
            {
                // An advancing thrower keeps coming while it throws ("hurls on the way in").
                _foeZ -= _unit.Speed * dt;
                walking = true;
            }

            _sinceAttack += dt;
            _takeAge += dt;
            _cooldown -= dt;
            dist = Mathf.Abs(_foeZ - _heroZ);
            var slack = dist - (_unit.Range + _unit.Radius + _targetRadius);
            var closing = float.IsNaN(_lastSlack) ? 0f : Mathf.Min(Mathf.Max((_lastSlack - slack) / dt, 0f), 30f);
            _lastSlack = slack;
            FoeAttack(slack, closing);

            MoveRocks(dt);

            // Walked through the stand-in: go again.
            if (_foeZ <= _heroZ + 0.5f)
            {
                Restart();
                return;
            }

            // ---- view (RunnerLevelView.AnimateFoes) ----
            _rig.Slot.position = new Vector3(_foeX, 0f, _foeZ);
            _rig.Face(new Vector3(0f - _foeX, 0f, _heroZ - _foeZ));
            _rig.SetWalkRate(RunnerWalkCadence.Rate(RunnerWalkCadence.FoeGroundSpeed(_unit.Speed, false, _roadSpeed), RunnerWalkCadence.ClipGroundSpeed(_rig.Data, _unit.Scale)));
            _rig.SetEvaluateEvery(1);
            var attacking = _inTake || _sinceAttack < _unit.Cycle + 0.25f;
            switch (RunnerWalkingShooterFoes.BodyFor(walking, attacking, _inTake || _rig.HoldsSwipe, RunnerWalkingShooterFoes.Applies(_rig.Data.Name)))
            {
                case RunnerFoeBody.AttackWalking:
                    _rig.WalkUnderAttack(true);
                    break;
                case RunnerFoeBody.AttackStanding:
                    _rig.WalkUnderAttack(false);
                    break;
                case RunnerFoeBody.Attack:
                    break;
                case RunnerFoeBody.Walk:
                    _rig.Walk();
                    break;
                default:
                    _rig.Rest();
                    break;
            }

            if (_target != null)
            {
                _target.position = new Vector3(0f, 0f, _heroZ);
            }

            Place();
        }

        private void LateUpdate()
        {
            _rig?.Late(Time.deltaTime);
            if (_rig == null)
            {
                return;
            }

            // RunnerLevelView.SeatThrowsInClaws.
            foreach (var t in _rocks)
            {
                if (!t.Seat)
                {
                    continue;
                }

                t.Seat = false;
                if (RunnerLevelView.BlightrootClaw(_rig) is { } c)
                {
                    var line = new Vector3(t.DX, 0f, t.DZ);
                    t.Aim = Mathf.Max(0.5f, t.Aim - Vector3.Dot(t.FlightAt - t.Start, line));
                    t.Start = t.FlightAt;
                    t.Launch = c - t.FlightAt;
                    t.Root.position = c;
                    t.Trail.Clear();
                }
            }
        }

        /// <summary>RunnerRun.FoeAttacks for one ranged foe and no barriers.</summary>
        private void FoeAttack(float slack, float closing)
        {
            if (_inTake)
            {
                _takeClock += Time.deltaTime;
                if (_cooldown <= 0f && slack <= 0f)
                {
                    _inTake = false;
                    Release();
                }
                else if (_takeClock > _takeRelease + RunnerRules.FoeTakeGraceSeconds)
                {
                    _inTake = false;
                    _last = "take lapsed (target out of reach)";
                }

                if (slack > 0f)
                {
                    _cooldown = Mathf.Max(_cooldown, 0f);
                }

                return;
            }

            if (slack > 0f)
            {
                _cooldown = Mathf.Max(_cooldown, 0f);
            }

            if (_cooldown > _plan.Release || slack - (closing * _plan.Release) > 0f)
            {
                return;
            }

            var windingUp = _takeAge * _takeSpeed < _plan.Release * _plan.Speed && _cooldown > 0f;
            if (windingUp && !(_cooldown <= 0f && slack <= 0f))
            {
                return;
            }

            var lead = Mathf.Max(_cooldown, slack > 0f && closing > 1e-4f ? slack / closing : 0f);
            StartTake(lead);
            if (_cooldown <= 0f && slack <= 0f)
            {
                _inTake = false;
                Release();
            }
        }

        /// <summary>RunnerRun.StartFoeTake, then the view's AttackStarted (RunnerRig.StartTake at the take's speed).</summary>
        private void StartTake(float lead)
        {
            _sinceAttack = 0f;
            _takeClock = 0f;
            _takeAge = 0f;
            if (_plan.Release <= 0f)
            {
                _inTake = false;
                return;
            }

            var speed = _plan.Speed;
            var release = _plan.Release;
            var leadIn = Mathf.Max(lead, 0f);
            if (Mathf.Abs(leadIn - release) > 0.02f)
            {
                var clipRelease = release * speed;
                speed = Mathf.Clamp(leadIn > 1e-4f ? clipRelease / leadIn : RunnerAttackTiming.MaxSpeed, RunnerAttackTiming.MinFoeSpeed, RunnerAttackTiming.MaxSpeed);
                release = clipRelease / speed;
            }

            _takeSpeed = speed;
            _takeRelease = release;
            _inTake = true;
            _rig!.StartTake(speed);
            _last = "take x" + speed.ToString("0.00") + ", throw in " + release.ToString("0.00") + " s";
        }

        /// <summary>RunnerRun.ReleaseFoeTake (a ranged throw) and the view's TakeShot for Blightroot.</summary>
        private void Release()
        {
            _cooldown = _unit!.Cycle;
            _throws++;
            var dir = _heroZ >= _foeZ ? 1f : -1f;
            var sx = _foeX;
            var sz = _foeZ + (0.4f * dir);
            var (ax, az) = RunnerRun.FoeAim(sx, sz, 0f, _heroZ, _unit.ShotSpeed, squadWalks ? _roadSpeed : 0f);
            var flight = Mathf.Max(_unit.Range, Mathf.Sqrt((ax * ax) + (az * az))) + RunnerRules.ShotOvershoot + 2f;
            var len = Mathf.Sqrt((ax * ax) + (az * az));
            var t = _spare.Count > 0 ? _spare.Pop() : NewRock();
            t.X = sx;
            t.Z = sz;
            t.DX = len > 1e-4f ? ax / len : 0f;
            t.DZ = len > 1e-4f ? az / len : -1f;
            t.Left = flight;
            var at = new Vector3(sx, RunnerLevelView.ShotHeight, sz);
            var from = RunnerLevelView.BlightrootClaw(_rig!);
            // As the runner (RunnerLevelView.StraightFrom): one straight line from the claw to the target.
            t.Start = at;
            t.Aim = Mathf.Max(1f, ((0f - sx) * t.DX) + ((_heroZ - sz) * t.DZ));
            t.Launch = from is { } origin ? origin - at : Vector3.zero;
            t.LaunchLeft = 0f;
            if (from is { } o)
            {
                at = o;
            }

            // As the runner: re-seated in the claw in LateUpdate, once this frame's pose is on the bones.
            t.Seat = true;
            t.FlightAt = new Vector3(sx, RunnerLevelView.ShotHeight, sz);
            t.Root.position = at;
            t.Root.rotation = Random.rotation;
            t.Spin = RunnerLevelView.RockSpin();
            t.Root.gameObject.SetActive(true);
            t.Trail.Clear();
            _rocks.Add(t);
            _last = "throw #" + _throws + " at clip frame " + LockedBattleHits.BlightrootThrowFrame + (from != null ? " from the left claw" : " from the sim point (no hand bone)");
        }

        private void MoveRocks(float dt)
        {
            for (var i = _rocks.Count - 1; i >= 0; i--)
            {
                var t = _rocks[i];
                var step = _unit!.ShotSpeed * dt;
                t.X += t.DX * step;
                t.Z += t.DZ * step;
                t.Left -= step;
                var to = new Vector3(t.X, RunnerLevelView.ShotHeight, t.Z);
                t.FlightAt = to;
                // RunnerLevelView's straight rock: the claw offset shrinks with the distance flown, to 0 at the target,
                // and it tumbles on the way.
                var line = new Vector3(t.DX, 0f, t.DZ);
                var k = Mathf.Max(0f, 1f - (Vector3.Dot(to - t.Start, line) / t.Aim));
                to += t.Launch * k;
                t.Root.position = to;
                t.Root.Rotate(t.Spin * dt, Space.Self);

                var r = _targetRadius + RunnerRules.ShotHalfWidth;
                var hit = (t.X * t.X) + ((t.Z - _heroZ) * (t.Z - _heroZ)) <= r * r;
                if (hit || t.Left <= 0f)
                {
                    _rocks.RemoveAt(i);
                    Park(t);
                }
            }
        }

        /// <summary>The runner's rock shot (RunnerLevelView.NewShot + Dress for Blightroot).</summary>
        private Rock NewRock()
        {
            var go = new GameObject("BlightrootRock");
            go.transform.SetParent(transform, false);
            var head = new GameObject("Rock");
            head.transform.SetParent(go.transform, false);
            var filter = head.AddComponent<MeshFilter>();
            var hr = head.AddComponent<MeshRenderer>();
            var trail = go.AddComponent<TrailRenderer>();
            trail.textureMode = LineTextureMode.Stretch;
            trail.minVertexDistance = 0.12f;
            trail.numCapVertices = 0;
            trail.endWidth = 0f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            RunnerLevelView.DressBlightrootRock(filter, hr, trail);
            return new Rock { Root = go.transform, Trail = trail };
        }

        private void Park(Rock t)
        {
            t.Root.gameObject.SetActive(false);
            _spare.Push(t);
        }

        // ---------- scene ----------

        private void Keys()
        {
            var k = Keyboard.current;
            if (k == null)
            {
                return;
            }

            if (k.spaceKey.wasPressedThisFrame)
            {
                _paused = !_paused;
            }

            if (k.rKey.wasPressedThisFrame)
            {
                Restart();
            }

            if (k.cKey.wasPressedThisFrame)
            {
                _camMode = (_camMode + 1) % 3;
                Place();
            }

            if (k.hKey.wasPressedThisFrame && _target != null)
            {
                _target.gameObject.SetActive(!_target.gameObject.activeSelf);
            }

            if (k.leftBracketKey.wasPressedThisFrame)
            {
                _timeScale = Mathf.Max(0.1f, _timeScale * 0.5f);
            }

            if (k.rightBracketKey.wasPressedThisFrame)
            {
                _timeScale = Mathf.Min(1f, _timeScale * 2f);
            }
        }

        private void Place()
        {
            if (_cam == null)
            {
                return;
            }

            Vector3 pos;
            Vector3 look;
            switch (_camMode)
            {
                case 0:
                {
                    // The runner's camera on the squad (RunnerLevelView.PlaceCamera, one-row squad, centred).
                    var focus = new Vector3(0f, 0f, RunnerFraming.FocusZ(_heroZ));
                    pos = focus + new Vector3(RunnerFraming.CameraSide, RunnerFraming.CameraHeight, -RunnerFraming.CameraBack);
                    look = focus + new Vector3(0f, RunnerFraming.CameraLookHeight, RunnerFraming.CameraLookAhead);
                    break;
                }

                case 1:
                {
                    // Side on, framing him and the rock's flight.
                    var mid = (_foeZ + _heroZ) * 0.5f;
                    var span = Mathf.Max(8f, Mathf.Abs(_foeZ - _heroZ) * 0.75f);
                    pos = new Vector3(-span, 2.2f, mid);
                    look = new Vector3(0f, 1.6f, mid);
                    break;
                }

                default:
                {
                    // Close three-quarter on him, to watch the claw release.
                    pos = new Vector3(-3.6f, 2.8f, _foeZ - 5.5f);
                    look = new Vector3(0f, 1.9f, _foeZ);
                    break;
                }
            }

            _cam.transform.position = pos;
            _cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
        }

        private void BuildCamera()
        {
            var go = new GameObject("PreviewCamera");
            go.transform.SetParent(transform, false);
            _cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = LockedBattleGround.Horizon;
            CameraAspectFit.Attach(_cam, RunnerFraming.FieldOfViewDegrees, RunnerFraming.ExtraViewBelow);
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 120f;
        }

        /// <summary>RunnerLevelView.BuildLights.</summary>
        private void BuildLights()
        {
            var key = new GameObject("RunnerKeyLight");
            key.transform.SetParent(transform, false);
            key.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
            var light = key.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.95f, 0.86f, 1f);
            light.shadows = LightShadows.Soft;
            var fill = new GameObject("RunnerFillLight");
            fill.transform.SetParent(transform, false);
            fill.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
            var f = fill.AddComponent<Light>();
            f.type = LightType.Directional;
            f.intensity = 0.35f;
            f.color = new Color(0.75f, 0.82f, 1f, 1f);
            f.shadows = LightShadows.None;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.46f, 0.38f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.14f, 1f);
        }

        /// <summary>Plain grass and a dirt strip with metre ticks every 5 m (not the runner's painted road).</summary>
        private void BuildGround()
        {
            Slab("Grass", new Vector3(0f, -0.06f, 40f), new Vector3(60f, 0.1f, 200f), new Color(0.33f, 0.45f, 0.24f, 1f));
            Slab("Road", new Vector3(0f, -0.05f, 40f), new Vector3(7f, 0.1f, 200f), new Color(0.52f, 0.42f, 0.3f, 1f));
            for (var z = -40; z <= 120; z += 5)
            {
                Slab("Tick" + z, new Vector3(-3.9f, -0.02f, z), new Vector3(0.6f, 0.05f, 0.12f), new Color(0.9f, 0.88f, 0.8f, 1f));
            }
        }

        private void Slab(string name, Vector3 at, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Lit(color);
        }

        /// <summary>The squad's lead as a plain capsule of its body radius (Lyra's), so the throw has somewhere to go.</summary>
        private void BuildStandIn()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "StandInHero";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var body = go.transform;
            var root = new GameObject("StandIn").transform;
            root.SetParent(transform, false);
            body.SetParent(root, false);
            body.localPosition = new Vector3(0f, 0.9f, 0f);
            body.localScale = new Vector3(_targetRadius * 2f, 0.9f, _targetRadius * 2f);
            body.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.35f, 0.55f, 0.95f, 1f));
            _target = root;
        }

        private static Material Lit(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor"))
            {
                m.SetColor("_BaseColor", c);
            }

            m.color = c;
            return m;
        }

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 60) };
            var u = _unit;
            var text = u == null
                ? "Blightroot preview: runner_levels.json unreadable (see Console)."
                : "Blightroot (runner)  dmg " + u.Damage + "  cycle " + u.Cycle + " s  scale " + u.Scale + "  rock x" + RunnerLevelView.BlightrootRockScale
                  + "\nto target " + Mathf.Abs(_foeZ - _heroZ).ToString("0.0") + " m (range " + u.Range + ")   pose " + (_rig?.Pose ?? "-")
                  + "\n" + _last + "   throws " + _throws + "   speed x" + _timeScale.ToString("0.##") + (_paused ? "  PAUSED" : "")
                  + "\nSpace pause  R restart  C camera  [ ] slow-mo  H hide stand-in";
            GUI.Label(new Rect(12, 12, Screen.width - 24, style.fontSize * 6), text, style);
        }
    }
}
