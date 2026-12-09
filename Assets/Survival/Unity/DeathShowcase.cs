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
    /// Grid view (Derek 2026-12-07: "update the test scene so I can see all characters at once"), the default: every
    /// fighter stands in a grid laid out in the camera's own left/right and near/far directions, with its name under it,
    /// one camera frames the whole grid from the renderer bounds, and all the deaths start together after the rest and
    /// hold on the lie. R (or the "Replay all" button) replays them all. Tab (or the view button) switches to the old
    /// one-at-a-time cycle and back.
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class DeathShowcase : MonoBehaviour
    {
        private const float RestSeconds = 1.0f;
        private const float DeathSeconds = 6.0f;
        private const float CameraPitchDegrees = 16f;
        private const float GridPitchDegrees = 38f;
        private const float GridMargin = 1.06f;
        private const float GridGapMetres = 0.7f;
        private const float LabelGapMetres = 0.8f;
        /// <summary>Spacing as a multiple of the largest fighter footprint (standing height or lying length).</summary>
        private const float SpacingFactor = 1.5f;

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

        private readonly List<Cell> _grid = new List<Cell>();
        private bool _gridMode = true;
        private float _gridYaw;
        private float _singleYaw = 35f;
        private GUIStyle? _nameStyle;
        private bool _gridBoundsSeeded;
        private Bounds _gridBounds;
        private float _cellSpan = 2f;
        private float _cellHalf = 2f;
        private float _cellTall = 2f;
        private float _gridLogClock;
        private int _gridLogStage;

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
            // The battle fog (16-48 m) would wash out the far rows of a grid seen from far back.
            RenderSettings.fog = false;
            if (_gridMode)
            {
                ShowGrid();
            }
            else
            {
                Show(0);
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame)
                {
                    SetGridMode(!_gridMode);
                }

                if (_gridMode)
                {
                    if (kb.rKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                    {
                        ReplayAll();
                    }
                }
                else
                {
                    if (kb.rightArrowKey.wasPressedThisFrame)
                    {
                        Show(_index + 1);
                    }
                    else if (kb.leftArrowKey.wasPressedThisFrame)
                    {
                        Show(_index - 1);
                    }
                    else if (kb.spaceKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame)
                    {
                        Restart();
                    }

                    if (kb.pKey.wasPressedThisFrame)
                    {
                        _paused = !_paused;
                    }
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
            if (_gridMode)
            {
                if (!_dying && _clock >= RestSeconds)
                {
                    _dying = true;
                    _clock = 0f;
                    foreach (var cell in _grid)
                    {
                        if (cell.Built)
                        {
                            cell.HasDeath = PlayCell(cell, BattleDeath.PoseName);
                        }
                    }
                }

                return;
            }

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
            if (_gridMode)
            {
                foreach (var cell in _grid)
                {
                    if (cell.Slot != null)
                    {
                        cell.Ground?.Plant(cell.Slot.position.y);
                        CheckBody(cell);
                    }
                }

                PlaceGridCamera();
                LogGridState();
                return;
            }

            if (_slot != null)
            {
                _ground?.Plant(_slot.position.y);
            }

            PlaceCamera();
        }

        /// <summary>One fighter on the grid: its slot on the ground, the sized actor, its grounding and its pose player.</summary>
        private sealed class Cell
        {
            public Cell(LockedBattleFighter data)
            {
                Data = data;
            }

            public LockedBattleFighter Data { get; }
            public Transform? Slot;
            public Transform? Host;
            public float Extent;
            public bool Outlier;
            public LockedBattleGrounding? Ground;
            public System.Func<string, bool> Play = _ => false;
            public bool Built;
            public bool HasDeath;

            /// <summary>Standing size in metres after the design-height scaling: x across, z deep, y tall.</summary>
            public Vector3 Size;
        }

        /// <summary>
        /// Never moves a body. If a fighter's skins grow far beyond its cell (a clip or pose that the rig cannot play, for
        /// example a unit-scale mismatch), say so once in the log with the numbers, and leave it out of the camera framing.
        /// </summary>
        private void CheckBody(Cell cell)
        {
            if (cell.Slot == null || cell.Host == null || !cell.Built || cell.Outlier)
            {
                return;
            }

            if (!TryBodyBounds(cell, out var b))
            {
                return;
            }

            cell.Extent = Mathf.Max(cell.Extent, Mathf.Max(b.size.x, b.size.z));
            if (IsOutlier(b, cell.Slot.position))
            {
                cell.Outlier = true;
                Debug.LogError("Death showcase: " + cell.Data.Name + " is out of its cell (body " + b.size.ToString("0.0") + " m at " + b.center.ToString("0.0")
                    + ", slot " + cell.Slot.position.ToString("0.0") + "). Left out of the camera framing. Check that its death clip uses the rig's units and scale.");
            }
        }

        /// <summary>True when a bound is far larger than any fighter, or centred far from its slot.</summary>
        private bool IsOutlier(Bounds b, Vector3 slot)
        {
            var limit = Mathf.Max(_cellSpan * 3f, 6f);
            var dx = b.center.x - slot.x;
            var dz = b.center.z - slot.z;
            return b.size.x > limit || b.size.z > limit || b.size.y > limit || (dx * dx) + (dz * dz) > limit * limit || b.center.y > limit;
        }

        private static bool TryBodyBounds(Cell cell, out Bounds bounds)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            if (cell.Host == null)
            {
                return false;
            }

            var seeded = false;
            foreach (var r in cell.Host.GetComponentsInChildren<SkinnedMeshRenderer>(false))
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

        /// <summary>Editor.log trail: where every slot and body is 0.5 s, 3 s and 7 s into a replay, so the layout can be checked from the log.</summary>
        private void LogGridState()
        {
            _gridLogClock += Time.deltaTime;
            var due = _gridLogStage == 0 ? 0.5f : _gridLogStage == 1 ? 3f : _gridLogStage == 2 ? 7f : float.MaxValue;
            if (_gridLogClock < due)
            {
                return;
            }

            _gridLogStage++;
            var sb = new System.Text.StringBuilder("Death showcase at " + _gridLogClock.ToString("0.0") + " s (cell half-width " + _cellHalf.ToString("0.00") + " m):");
            foreach (var cell in _grid)
            {
                if (cell.Slot == null)
                {
                    continue;
                }

                var has = TryBodyBounds(cell, out var b);
                sb.Append("\n  ").Append(cell.Data.Name).Append(" slot=").Append(cell.Slot.position.ToString("0.00"))
                    .Append(has ? " body=" + b.center.ToString("0.00") + " size=" + b.size.ToString("0.00") : " body=none")
                    .Append(" host=").Append(cell.Host != null ? cell.Host.position.ToString("0.00") : "none")
                    .Append(cell.Outlier ? " OUTLIER" : string.Empty);
            }

            Debug.Log(sb.ToString());
        }

        private void SetGridMode(bool grid)
        {
            if (grid == _gridMode)
            {
                return;
            }

            if (grid)
            {
                _singleYaw = _yaw;
                ClearSingle();
                ShowGrid();
            }
            else
            {
                _gridYaw = _yaw;
                ClearGrid();
                _gridMode = false;
                _yaw = _singleYaw;
                Show(_index);
            }
        }

        private void ShowGrid()
        {
            _gridMode = true;
            _yaw = _gridYaw;
            _gridBoundsSeeded = false;
            ClearGrid();
            foreach (var data in _cast)
            {
                var cell = new Cell(data);
                _grid.Add(cell);
                var slot = new GameObject(data.Name + "Slot").transform;
                slot.SetParent(transform, false);
                var host = new GameObject(data.Name + "Actor").transform;
                host.SetParent(slot, false);
                cell.Slot = slot;
                cell.Host = host;
                if (!Build(data, host, out var bounds, out var play))
                {
                    Debug.LogError("Death showcase: " + data.Name + " did not build.");
                    cell.Size = new Vector3(1f, data.DesignHeightMetres, 1f);
                    continue;
                }

                cell.Play = play;
                cell.Built = true;
                // Sized as in the battle (design height), feet on the ground, as the one-at-a-time view does.
                var height = bounds.size.y;
                var scale = height > 1e-4f ? data.DesignHeightMetres / height : 1f;
                host.localScale = Vector3.one * scale;
                host.localPosition = new Vector3(0f, -bounds.min.y * scale, 0f);
                cell.Ground = new LockedBattleGrounding(host);
                LockedBattleGround.AddContactShadow(slot, bounds.size.x * scale, bounds.size.z * scale);
                cell.Size = bounds.size * scale;
                PlayCell(cell, data.RestPoseName);
            }

            LayOutGrid();
            ReplayAll();
            PlaceGridCamera();
        }

        /// <summary>
        /// Rows and columns in the camera's frame: columns run along the camera's right, rows from the back to the front.
        /// Picks the column count whose grid aspect on screen is closest to the screen aspect, so the fighters are as large
        /// as they can be. Spacing comes from the largest standing body, plus room under each for its name label.
        /// </summary>
        private void LayOutGrid()
        {
            var n = _grid.Count;
            if (n == 0)
            {
                return;
            }

            var view = Quaternion.Euler(0f, _gridYaw + 180f, 0f);
            var right = view * Vector3.right;
            var away = view * Vector3.forward; // from the camera into the scene
            var pitch = GridPitchDegrees * Mathf.Deg2Rad;

            var maxW = 1f;
            var maxD = 1f;
            var maxH = 1f;
            foreach (var cell in _grid)
            {
                var s = WorldFootprint(cell.Size, view);
                maxW = Mathf.Max(maxW, s.x);
                maxD = Mathf.Max(maxD, s.z);
                maxH = Mathf.Max(maxH, cell.Size.y);
            }

            // A body lying after its death is about as long as it stood tall, so a cell is at least 1.5 times the larger of
            // the standing footprint and the standing height, plus a gap. Bodies never share a cell.
            var span = Mathf.Max(Mathf.Max(maxW, maxD), maxH);
            _cellSpan = span;
            _cellTall = maxH;
            var colSpacing = (span * SpacingFactor) + GridGapMetres;
            _cellHalf = colSpacing * 0.5f;
            // A row's bodies and the name labels under them, projected onto the screen's vertical, must clear the next row.
            var rowDepth = (span * SpacingFactor) + GridGapMetres;
            var rowSpacing = Mathf.Max(rowDepth, ((maxH * Mathf.Cos(pitch)) + LabelGapMetres + 0.4f) / Mathf.Max(0.2f, Mathf.Sin(pitch)));

            var aspect = Screen.height > 0 ? Screen.width / (float)Screen.height : 16f / 9f;
            var bestCols = 1;
            var bestScore = float.MaxValue;
            for (var cols = 1; cols <= n; cols++)
            {
                var rows = Mathf.CeilToInt(n / (float)cols);
                var w = cols * colSpacing;
                var d = ((rows * rowSpacing * Mathf.Sin(pitch)) + (maxH * Mathf.Cos(pitch))) ;
                var score = Mathf.Abs(Mathf.Log((w / d) / aspect)) + (0.04f * ((cols * rows) - n));
                if (score < bestScore)
                {
                    bestScore = score;
                    bestCols = cols;
                }
            }

            var columns = bestCols;
            var rowCount = Mathf.CeilToInt(n / (float)columns);
            for (var i = 0; i < n; i++)
            {
                var row = i / columns;
                var col = i % columns;
                var inRow = Mathf.Min(columns, n - (row * columns));
                var x = (col - ((inRow - 1) * 0.5f)) * colSpacing;
                var z = (((rowCount - 1) * 0.5f) - row) * rowSpacing; // row 0 at the back
                var cell = _grid[i];
                if (cell.Slot != null)
                {
                    cell.Slot.position = (right * x) + (away * z);
                }
            }

            var sb = new System.Text.StringBuilder();
            sb.Append("Death showcase grid: ").Append(n).Append(" fighters, ").Append(columns).Append(" columns x ").Append(rowCount)
                .Append(" rows, cell ").Append(colSpacing.ToString("0.00")).Append(" x ").Append(rowSpacing.ToString("0.00"))
                .Append(" m (span ").Append(span.ToString("0.00")).Append(", tallest ").Append(maxH.ToString("0.00")).Append(").");
            foreach (var cell in _grid)
            {
                var pos = cell.Slot != null ? cell.Slot.position : Vector3.zero;
                sb.Append("\n  ").Append(cell.Data.Name).Append(" built=").Append(cell.Built)
                    .Append(" size=").Append(cell.Size.ToString("0.00")).Append(" slot=").Append(pos.ToString("0.00"));
            }

            Debug.Log(sb.ToString());
        }

        /// <summary>Extent of an axis-aligned box of <paramref name="size"/> measured along the view's right and forward.</summary>
        private static Vector3 WorldFootprint(Vector3 size, Quaternion view)
        {
            var r = view * Vector3.right;
            var f = view * Vector3.forward;
            var w = (Mathf.Abs(r.x) * size.x) + (Mathf.Abs(r.z) * size.z);
            var d = (Mathf.Abs(f.x) * size.x) + (Mathf.Abs(f.z) * size.z);
            return new Vector3(w, size.y, d);
        }

        private Bounds ClampToCell(Bounds b, Vector3 slot)
        {
            var reach = _cellHalf * 1.25f;
            var min = new Vector3(Mathf.Max(b.min.x, slot.x - reach), Mathf.Max(b.min.y, -0.5f), Mathf.Max(b.min.z, slot.z - reach));
            var max = new Vector3(Mathf.Min(b.max.x, slot.x + reach), Mathf.Min(b.max.y, Mathf.Max(_cellTall * 2.5f, 3f)), Mathf.Min(b.max.z, slot.z + reach));
            if (max.x < min.x || max.y < min.y || max.z < min.z)
            {
                return new Bounds(slot, Vector3.zero);
            }

            var clamped = new Bounds((min + max) * 0.5f, Vector3.zero);
            clamped.SetMinMax(min, max);
            return clamped;
        }

        private void ReplayAll()
        {
            _dying = false;
            _clock = 0f;
            _gridLogClock = 0f;
            _gridLogStage = 0;
            foreach (var cell in _grid)
            {
                if (cell.Built)
                {
                    PlayCell(cell, cell.Data.RestPoseName);
                    cell.HasDeath = false;
                }
            }
        }

        private static bool PlayCell(Cell cell, string pose)
        {
            var ok = cell.Play(pose);
            cell.Ground?.Refresh();
            return ok;
        }

        private void ClearGrid()
        {
            foreach (var cell in _grid)
            {
                if (cell.Slot != null)
                {
                    cell.Slot.gameObject.SetActive(false);
                    Destroy(cell.Slot.gameObject);
                }
            }

            _grid.Clear();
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

        /// <summary>Frames every grid fighter (renderer bounds, plus the ground in front of each for its label).</summary>
        private void PlaceGridCamera()
        {
            if (_cam == null)
            {
                return;
            }

            var seeded = _gridBoundsSeeded;
            var bounds = _gridBounds;
            var rot = Quaternion.Euler(GridPitchDegrees, _yaw + 180f, 0f);
            var toCamera = -(rot * Vector3.forward);
            toCamera.y = 0f;
            toCamera = toCamera.sqrMagnitude > 1e-6f ? toCamera.normalized : Vector3.back;
            foreach (var cell in _grid)
            {
                if (cell.Slot == null)
                {
                    continue;
                }

                foreach (var r in cell.Slot.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)))
                    {
                        continue;
                    }

                    // A stray renderer (an effect mesh, a bad bound) must not pull the camera back: keep each one within a
                    // cell-sized box around its slot.
                    if (IsOutlier(r.bounds, cell.Slot.position))
                    {
                        continue;
                    }

                    var rb = ClampToCell(r.bounds, cell.Slot.position);
                    if (!seeded)
                    {
                        bounds = rb;
                        seeded = true;
                    }
                    else
                    {
                        bounds.Encapsulate(rb);
                    }
                }

                // Room on the ground in front of the slot for the name label.
                var label = cell.Slot.position + (toCamera * ((Mathf.Max(cell.Size.x, cell.Size.z) * 0.5f) + LabelGapMetres));
                if (!seeded)
                {
                    bounds = new Bounds(label, Vector3.zero);
                    seeded = true;
                }
                else
                {
                    bounds.Encapsulate(label);
                }
            }

            if (!seeded)
            {
                bounds = new Bounds(Vector3.zero, new Vector3(4f, 2f, 4f));
            }
            else
            {
                // Only ever grow, so the camera does not drift while the bodies fall and settle.
                _gridBounds = bounds;
                _gridBoundsSeeded = true;
            }

            var forward = rot * Vector3.forward;
            var camRight = rot * Vector3.right;
            var camUp = rot * Vector3.up;
            var target = bounds.center;
            var vHalf = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            var tanV = Mathf.Tan(vHalf);
            var tanH = tanV * Mathf.Max(0.1f, _cam.aspect);
            var dist = 1f;
            var ext = bounds.extents;
            for (var i = 0; i < 8; i++)
            {
                var corner = target + new Vector3(
                    (i & 1) == 0 ? -ext.x : ext.x,
                    (i & 2) == 0 ? -ext.y : ext.y,
                    (i & 4) == 0 ? -ext.z : ext.z);
                var rel = corner - target;
                var z = Vector3.Dot(rel, forward);
                var x = Mathf.Abs(Vector3.Dot(rel, camRight));
                var y = Mathf.Abs(Vector3.Dot(rel, camUp));
                dist = Mathf.Max(dist, (x / tanH) - z, (y / tanV) - z, _cam.nearClipPlane + 0.5f - z);
            }

            // Leave a little room at the top for the title and buttons.
            dist *= GridMargin * 1.06f;
            _cam.transform.SetPositionAndRotation(target - (forward * dist) + (camUp * (dist * 0.04f)), rot);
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

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            var small = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            small.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            var phase = !_dying ? "rest" : _hasDeath ? "dying" : "no death clip";
            if (_gridMode)
            {
                var missing = 0;
                foreach (var cell in _grid)
                {
                    if (_dying && cell.Built && !cell.HasDeath)
                    {
                        missing++;
                    }
                }

                var gridPhase = !_dying ? "rest" : "dying" + (missing > 0 ? ", " + missing + " without a death clip" : string.Empty);
                GUI.Label(new Rect(20, 16, 900, 40), "All " + _grid.Count + " fighters   (" + gridPhase + ")", style);
                GUI.Label(new Rect(20, 56, 900, 24), "R / Space: replay all    Tab: one at a time    A / D: turn camera", small);
                DrawGridLabels();
            }
            else
            {
                GUI.Label(new Rect(20, 16, 900, 40), (_index + 1) + " / " + _cast.Count + "   " + _status + "   (" + phase + ")" + (_paused ? "   [paused on this one]" : string.Empty), style);
                GUI.Label(new Rect(20, 56, 900, 24), "Right / Left: next, previous    Space: replay    P: stay on this one    Tab: all at once    A / D: turn camera", small);
            }

            var bx = Screen.width - 190f;
            if (GUI.Button(new Rect(bx, 16, 170, 34), _gridMode ? "Replay all (R)" : "Replay (Space)"))
            {
                if (_gridMode)
                {
                    ReplayAll();
                }
                else
                {
                    Restart();
                }
            }

            if (GUI.Button(new Rect(bx, 56, 170, 34), _gridMode ? "One at a time (Tab)" : "All at once (Tab)"))
            {
                SetGridMode(!_gridMode);
            }
        }

        /// <summary>Each fighter's name on the ground just in front of it (toward the camera), projected to the screen.</summary>
        private void DrawGridLabels()
        {
            if (_cam == null)
            {
                return;
            }

            if (_nameStyle == null)
            {
                _nameStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 48f), 12, 26),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                };
            }

            var toCamera = -_cam.transform.forward;
            toCamera.y = 0f;
            toCamera = toCamera.sqrMagnitude > 1e-6f ? toCamera.normalized : Vector3.back;
            const float w = 220f;
            const float h = 30f;
            foreach (var cell in _grid)
            {
                if (cell.Slot == null)
                {
                    continue;
                }

                var front = (Mathf.Max(cell.Size.x, cell.Size.z) * 0.5f) + 0.35f;
                var world = cell.Slot.position + (toCamera * front) + (Vector3.up * 0.05f);
                var sp = _cam.WorldToScreenPoint(world);
                if (sp.z <= 0f)
                {
                    continue;
                }

                var rect = new Rect(sp.x - (w * 0.5f), Screen.height - sp.y - (h * 0.5f), w, h);
                var text = cell.Built ? cell.Data.Name : cell.Data.Name + " (did not build)";
                if (_dying && cell.Built && !cell.HasDeath)
                {
                    text += " (no death clip)";
                }

                _nameStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, w, h), text, _nameStyle);
                _nameStyle.normal.textColor = Color.white;
                GUI.Label(rect, text, _nameStyle);
            }
        }
    }
}
