using System.Collections.Generic;
using Survival.Domain.Audio;
using Survival.Domain.Campaign;
using Survival.Domain.Roster;
using Survival.Domain.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace Survival.Unity
{
    /// <summary>
    /// Configured mode of the locked battle (Play → Battle Setup → Fight). Only when <see cref="BattleHandoff.Pending"/>
    /// holds a lineup at boot; otherwise every method here is a no-op and BattleLocked plays its standalone demo.
    /// The lineup's heroes and villains spawn on their own locked rigs with their three-attack rotations and hit
    /// reactions, lane by lane (lanes as wide as their widest body, 2x dragons get wide lanes). Each landed hit deals
    /// damage (<see cref="BattleCombat"/>); a fighter at 0 HP plays its death clip and lies where it fell (<see cref="BattleDeath"/>),
    /// and whoever it fought retargets the nearest
    /// standing opponent. When one side is down (or at the timeout, or on Retreat) the winners rest, a VICTORY / DEFEAT
    /// banner shows, and the result goes back through <see cref="BattleHandoff.Complete"/>.
    /// </summary>
    public sealed partial class LockedBattleDemo
    {
        private const float DefeatHoldSeconds = 0.25f;
        private const float DefeatShrinkSeconds = 0.6f;
        private const float EndBannerSeconds = 2.2f;


        private BattleLineup? _config;
        private BattleCombat? _combat;
        private RectTransform? _hud;
        private HeroHpPanel? _heroPanel;
        private float _arenaRadius = BattleArena.MinArenaRadiusMetres;
        private HeroHpPanel? _enemyPanel;
        private Text? _clock;
        private Text? _score;
        private Text? _banner;
        private bool _ended;
        private float _endAge;
        private readonly List<DamagePop> _pops = new List<DamagePop>();

        /// <summary>True while this battle runs a handed-off lineup.</summary>
        public bool Configured => _config != null;

        private sealed class DamagePop
        {
            public Text Text = null!;
            public Vector3 World;
            public float Age;
        }

        private sealed partial class Fighter
        {
            public CombatUnit? Unit { get; set; }
            public bool Down { get; set; }
            public float DownAge { get; set; }

            /// <summary>The fighter is playing its own death clip (<see cref="BattleDeath"/>) and stays lying where it fell; false
            /// for a fighter without one yet, which shrinks away instead.</summary>
            public bool DeathClip { get; set; }
            public RectTransform? Bar { get; set; }
            public Image? BarFill { get; set; }
            public float ShownFraction { get; set; } = 1f;

            /// <summary>Lane width this fighter stands in (the bar stays inside it).</summary>
            public float LaneWidth { get; set; } = BattleLaneLayout.BaseLaneMetres;

            /// <summary>Widest point of the body sideways (metres, battle scale, wings included).</summary>
            public float BarHalfWidth { get; set; }

            public float BarMeasureAge { get; set; }
        }

        private bool BootConfigured()
        {
            var lineup = BattleHandoff.Pending;
            if (lineup == null)
            {
                return false;
            }

            _config = lineup;
            _combat = new BattleCombat(lineup);

            // One open arena, no lanes (Derek 2026-10-28): each side starts in a shallow arc facing the other, slots as
            // wide as each body; the lineup's lane order only sets who stands where.
            var spawn = new List<(CombatUnit Unit, LockedBattleFighter Data)>();
            var big = false;
            foreach (var unit in _combat.Units)
            {
                if (!TryRoster(unit.Fighter.Fighter, out var data))
                {
                    Debug.LogWarning("Locked battle (configured): no roster fighter named " + unit.Fighter.Fighter + "; skipped.");
                    continue;
                }

                big |= LockedBattleRoster.BattleScaleOf(data) > 1.01f;
                spawn.Add((unit, data));
            }

            spawn.Sort((a, b) => a.Unit.Fighter.Lane.CompareTo(b.Unit.Fighter.Lane));
            var halfGap = LockedBattleRoster.StartHalfGapMetres * (big ? 1.4f : 1f);
            var starts = new List<(float X, float Z)>();
            foreach (var heroes in new[] { true, false })
            {
                var side = spawn.FindAll(e => (e.Unit.Side == CampaignSide.Hero) == heroes);
                var halves = new List<float>();
                foreach (var e in side)
                {
                    halves.Add(BattleHpBarLayout.HalfWidthOf(e.Data.Name, e.Data.DesignHeightMetres, LockedBattleRoster.BattleScaleOf(e.Data)));
                }

                var at = BattleArena.Starts(halves, halfGap, heroes);
                for (var k = 0; k < side.Count; k++)
                {
                    var (unit, data) = side[k];
                    var f = Spawn(data);
                    f.Unit = unit;
                    f.StartPosition = new Vector3(at[k].X, 0f, at[k].Z);
                    f.StartRotation = Quaternion.Euler(0f, heroes ? 0f : 180f, 0f);
                    f.Slot.SetPositionAndRotation(f.StartPosition, f.StartRotation);
                    f.BarHalfWidth = BattleHpBarLayout.HalfWidthOf(data.Name, data.DesignHeightMetres, f.BattleScale);
                    _fighters.Add(f);
                    starts.Add(at[k]);
                }
            }

            _arenaRadius = BattleArena.ArenaRadius(starts);

            foreach (var f in _fighters)
            {
                f.Target = NearestFoe(f);
            }

            BuildLights();
            LockedBattleArena.Build(transform, _arenaRadius);
            _camera = gameObject.GetComponent<LockedBattleCamera>() ?? gameObject.AddComponent<LockedBattleCamera>();
            _camera.SetField(FieldBounds(), autoOrbit: true);
            BuildConfiguredHud();
            Restart();
            Debug.Log("Locked battle (configured): " + lineup.Stage.Name + ", " + lineup.Heroes.Count + " hero(es) vs " + lineup.Enemies.Count + " villain(s) in one open arena (radius " + _arenaRadius.ToString("0.0") + " m).");
            return true;
        }

        private static bool TryRoster(string name, out LockedBattleFighter fighter) =>
            LockedBattleRoster.TryFind(name, out fighter);

        private Fighter? NearestFoe(Fighter from)
        {
            if (_combat == null || from.Unit == null)
            {
                return null;
            }

            var positions = new Dictionary<int, (float, float)>();
            foreach (var f in _fighters)
            {
                if (f.Unit != null)
                {
                    var p = f.Built ? VisualPosition(f) : f.StartPosition;
                    positions[f.Unit.Uid] = (p.x, p.z);
                }
            }

            var engaged = new Dictionary<int, int>();
            foreach (var f in _fighters)
            {
                if (f != from && !f.Down && f.Target?.Unit != null)
                {
                    engaged.TryGetValue(f.Target.Unit.Uid, out var c);
                    engaged[f.Target.Unit.Uid] = c + 1;
                }
            }

            var unit = _combat.NearestFoe(from.Unit, u => positions.TryGetValue(u.Uid, out var p) ? p : (0f, 0f), u => engaged.TryGetValue(u.Uid, out var c) ? c : 0);
            if (unit == null)
            {
                return null;
            }

            foreach (var f in _fighters)
            {
                if (f.Unit == unit && f.Built && !f.Down)
                {
                    return f;
                }
            }

            return null;
        }

        /// <summary>Damage for a landed hit, the floating number, and a defeat when the HP runs out.</summary>
        private void OnConfiguredHit(Fighter attacker, Fighter target, int attackIndex)
        {
            if (_combat == null || attacker.Unit == null || target.Unit == null)
            {
                return;
            }

            var hits = LockedBattleRotation.HitCount(attacker.Data, attacker.Profile, attackIndex);
            var heavy = target.Reaction.Kind == BattleReactionKind.Stagger;
            var dmg = _combat.Hit(attacker.Unit, target.Unit, hits, heavy);
            if (dmg <= 0)
            {
                return;
            }

            PopDamage(target, dmg, heavy);
            if (!target.Unit.Alive)
            {
                Defeat(target);
            }
        }

        private void Defeat(Fighter f)
        {
            SurvivalAudio.Play(AudioEventMap.BattleDefeat(SurvivalAudio.Config, f.Data.Name, OnHeroSide(f)));
            f.Down = true;
            f.DownAge = 0f;
            f.Phase = Phase.Hold;
            f.AttackClipOn = false;
            // Its own death clip, played once and held on the lie (the killing blow's recoil runs into the fall); the
            // old shrink for a fighter whose death is not approved yet (BattleDeath.IsApproved) or that has none.
            f.DeathClip = BattleDeath.IsApproved(f.Data.Name) && f.Play(BattleDeath.PoseName);
            if (!f.DeathClip)
            {
                f.Play(f.Data.RestPoseName);
            }

            foreach (var other in _fighters)
            {
                if (other.Target == f && !other.Down)
                {
                    Retarget(other);
                }
            }
        }

        private void Retarget(Fighter f)
        {
            var next = NearestFoe(f);
            f.Target = next;
            if (next == null)
            {
                Rest(f);
                return;
            }

            if (f.Phase == Phase.Attack && !f.Data.AttackCyclesItself && f.AttackClipOn)
            {
                // Let the swing in progress finish; the rest-gap check walks it over (ConfiguredRewalk).
                return;
            }

            if (Distance(f, next) > StopDistance(f, next) + 0.3f)
            {
                f.RestForward = StrideForwardOf(f);
                BeginWalk(f);
            }
        }

        private static float StrideForwardOf(Fighter f) => f.StrideBone == null ? 0f : f.Slot.InverseTransformPoint(f.StrideBone.position).z;

        private static float Distance(Fighter a, Fighter b)
        {
            var d = VisualPosition(b) - VisualPosition(a);
            d.y = 0f;
            return d.magnitude;
        }

        private void Rest(Fighter f)
        {
            f.Phase = Phase.Hold;
            f.PhaseTime = 0f;
            f.AttackClipOn = false;
            f.AttackOffset = Vector3.zero;
            f.Play(f.Data.IdlePoseName);
        }

        /// <summary>
        /// Configured only: between swings (in the rest gap), a fighter whose target walked out of reach after a
        /// retarget walks over again. Returns true when it switched to the walk.
        /// </summary>
        private bool ConfiguredRewalk(Fighter f)
        {
            if (_config == null || f.Target == null)
            {
                return false;
            }

            LockedBattleRotation.Locate(f.Data, f.PhaseTime, out var index, out var into);
            var attack = LockedBattleRotation.AttackAt(f.Data, index);
            if (into < attack.Seconds || Distance(f, f.Target) <= StopDistance(f, f.Target) + 0.6f)
            {
                return false;
            }

            f.AttackClipOn = false;
            f.AttackOffset = Vector3.zero;
            f.Play(f.Data.IdlePoseName);
            f.RestForward = StrideForwardOf(f);
            BeginWalk(f);
            return true;
        }

        private void TickConfigured(float dt)
        {
            if (_combat == null)
            {
                return;
            }

            if (_time >= LockedBattleRoster.OpeningHoldSeconds)
            {
                _combat.Tick(dt);
            }

            foreach (var f in _fighters)
            {
                if (f.Down)
                {
                    f.DownAge += dt;
                }
            }

            for (var i = _pops.Count - 1; i >= 0; i--)
            {
                _pops[i].Age += dt;
                if (_pops[i].Age > 0.9f || _pops[i].Text == null)
                {
                    if (_pops[i].Text != null)
                    {
                        Destroy(_pops[i].Text.gameObject);
                    }

                    _pops.RemoveAt(i);
                }
            }

            // _config is cleared once the result is handed off, but the scene stays up (under the loading screen)
            // until it is unloaded: the HUD lines must not read it after that.
            if (_clock != null && _config != null)
            {
                var left = Mathf.Max(0f, (float)(_config!.TimeoutSeconds - _combat.Elapsed));
                _clock.text = ((int)left / 60) + ":" + ((int)left % 60).ToString("00");
            }

            if (_score != null && _config != null)
            {
                _score.text = "HEROES " + _combat.Standing(CampaignSide.Hero) + "/" + _config!.Heroes.Count + "   \u00b7   FOES " + _combat.Standing(CampaignSide.Villain) + "/" + _config.Enemies.Count;
            }

            if (_combat.Outcome == BattleOutcome.Ongoing)
            {
                return;
            }

            if (!_ended)
            {
                _ended = true;
                _endAge = 0f;
                SurvivalAudio.Play(_combat.Outcome == BattleOutcome.Won ? AudioCues.JingleWin : AudioCues.JingleLose);
                foreach (var f in _fighters)
                {
                    if (!f.Down)
                    {
                        f.Target = null;
                        Rest(f);
                    }
                }

                if (_banner != null)
                {
                    var won = _combat.Outcome == BattleOutcome.Won;
                    _banner.text = won ? "VICTORY!" : _combat.Retreated ? "RETREAT" : "DEFEAT";
                    _banner.color = won ? SurvivalVisuals.Reward : new Color(1f, 0.55f, 0.5f, 1f);
                    _banner.gameObject.SetActive(true);
                }
            }

            _endAge += dt;
            if (_banner != null)
            {
                var k = _endAge < 0.25f ? Mathf.Lerp(0.3f, 1.15f, _endAge / 0.25f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((_endAge - 0.25f) / 0.2f));
                _banner.rectTransform.localScale = new Vector3(k, k, 1f);
            }

            if (_endAge >= (_combat.Retreated ? 0.6f : EndBannerSeconds) && _config != null)
            {
                var result = _combat.Result();
                _config = null;
                BattleHandoff.Complete(result);
            }
        }

        private void LateConfigured()
        {
            if (_combat == null)
            {
                return;
            }

            var cam = Camera.main;
            FollowSun(cam);
            foreach (var f in _fighters)
            {
                if (f.Built && !f.Down)
                {
                    MeasureBody(f);
                }

                if (f.Unit != null && f.Unit.Side == CampaignSide.Hero)
                {
                    _heroPanel?.Set(f.Unit.Uid, f.Unit.Hp, f.Unit.MaxHp);
                }
                else if (f.Unit != null)
                {
                    _enemyPanel?.Set(f.Unit.Uid, f.Unit.Hp, f.Unit.MaxHp);
                }

                if (f.Down && !f.DeathClip)
                {
                    // Defeat without a death clip: a short beat, then the body shrinks away into the ground.
                    var u = Mathf.Clamp01((f.DownAge - DefeatHoldSeconds) / DefeatShrinkSeconds);
                    var k = 1f - (u * u);
                    f.Host.localScale = Vector3.one * (f.Scale * Mathf.Max(0.001f, k));
                    if (u >= 1f && f.Slot.gameObject.activeSelf)
                    {
                        f.Slot.gameObject.SetActive(false);
                    }
                }

                if (f.Bar == null || f.Unit == null)
                {
                    continue;
                }

                var show = !f.Down && cam != null && _hud != null;
                if (show)
                {
                    show = PlaceSideBar(f, cam!);
                }

                f.Bar.gameObject.SetActive(show);
                f.ShownFraction = Mathf.MoveTowards(f.ShownFraction, f.Unit.Fraction, Time.unscaledDeltaTime * 1.5f);
                if (f.BarFill != null)
                {
                    f.BarFill.rectTransform.anchorMax = new Vector2(1f, Mathf.Max(0.001f, f.ShownFraction));
                }
            }

            _heroPanel?.Tick(Time.unscaledDeltaTime);
            _enemyPanel?.Tick(Time.unscaledDeltaTime);
            foreach (var pop in _pops)
            {
                if (cam == null || _hud == null)
                {
                    break;
                }

                var screen = cam.WorldToScreenPoint(pop.World);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud, screen, null, out var at))
                {
                    pop.Text.rectTransform.anchoredPosition = at + new Vector2(0f, 90f * pop.Age);
                }

                var c = pop.Text.color;
                pop.Text.color = new Color(c.r, c.g, c.b, pop.Age < 0.55f ? 1f : Mathf.Lerp(1f, 0f, (pop.Age - 0.55f) / 0.35f));
                var s = pop.Age < 0.12f ? Mathf.Lerp(0.5f, 1.25f, pop.Age / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((pop.Age - 0.12f) / 0.15f));
                pop.Text.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>
        /// Vertical HP bar beside the fighter on its outer / back side (heroes their left, foes their right), clear of
        /// the body and wings and out of the lane between the sides. Placed in the fighter's start frame so it does not
        /// swing when the body turns to strike; drawn in screen space so it always faces the camera, upright, and kept
        /// at a readable height at any free-camera zoom.
        /// </summary>
        private bool PlaceSideBar(Fighter f, Camera cam)
        {
            var side = f.Unit!.Side;
            var (right, forward) = BattleHpBarLayout.Offset(side, f.BarHalfWidth, f.BattleScale, f.LaneWidth);
            var (bottom, top) = BattleHpBarLayout.Span(f.Data.DesignHeightMetres, f.BattleScale);
            var foot = f.Slot.position + (f.StartRotation * new Vector3(right, 0f, forward));
            foot.y = f.StartPosition.y;
            var low = cam.WorldToScreenPoint(foot + (Vector3.up * bottom));
            var high = cam.WorldToScreenPoint(foot + (Vector3.up * top));
            if (low.z <= 0f || high.z <= 0f
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud!, low, null, out var a)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud!, high, null, out var b))
            {
                return false;
            }

            var height = BattleHpBarLayout.HeightPx(Mathf.Abs(b.y - a.y));
            f.Bar!.anchoredPosition = new Vector2((a.x + b.x) * 0.5f, ((a.y + b.y) * 0.5f) - (height * 0.5f));
            f.Bar.sizeDelta = new Vector2(BattleHpBarLayout.WidthPx, height);
            return true;
        }

        /// <summary>
        /// Widest sideways extent of the rendered body (start frame), sampled over its first second so the bones have
        /// posed. Never narrower than the roster estimate (the dragons' known wing spans).
        /// </summary>
        private static void MeasureBody(Fighter f)
        {
            if (f.BarMeasureAge > 1f)
            {
                return;
            }

            f.BarMeasureAge += Time.unscaledDeltaTime;
            var axis = f.StartRotation * Vector3.right;
            var ahead = f.StartRotation * Vector3.forward;
            var origin = f.Slot.position;
            var widest = 0f;
            var deepest = 0f;
            foreach (var r in f.Host.GetComponentsInChildren<Renderer>(false))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled)
                {
                    continue;
                }

                var bb = r.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    widest = Mathf.Max(widest, Mathf.Abs(Vector3.Dot(corner - origin, axis)));
                    deepest = Mathf.Max(deepest, Mathf.Abs(Vector3.Dot(corner - origin, ahead)));
                }
            }

            // An axis-aligned box overstates a turned body; cap the measurement at the lane so a bad bound can't push
            // the bar into the next lane (Offset moves any excess backwards instead).
            f.BarHalfWidth = Mathf.Max(f.BarHalfWidth, Mathf.Min(widest, f.LaneWidth));

            // Front-to-back depth for the stand-off distance (BattleSpacing), from the start frame so a lunge or a turn
            // does not count (measured during the opening hold only); capped against the roster estimate.
            if (f.Phase == Phase.Hold)
            {
                f.HalfDepth = BattleSpacing.Measured(BattleSpacing.HalfDepthOf(f.Data.Name, f.Data.DesignHeightMetres, f.BattleScale), deepest);
            }
        }

        private void PopDamage(Fighter target, int dmg, bool heavy)
        {
            if (_hud == null)
            {
                return;
            }

            var text = SurvivalVisuals.Text(_hud, "Damage", "-" + dmg, heavy ? 44 : 34, TextAnchor.MiddleCenter, heavy ? new Color(1f, 0.82f, 0.3f, 1f) : Color.white);
            text.fontStyle = FontStyle.Bold;
            HookSkin.Outlined(text, 2.5f);
            var rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(220f, 70f);
            var jitter = new Vector3(Random.Range(-0.25f, 0.25f), 0f, 0f);
            _pops.Add(new DamagePop
            {
                Text = text,
                World = target.Slot.position + jitter + (Vector3.up * (target.Data.DesignHeightMetres * target.BattleScale * 0.8f)),
                Age = 0f
            });
        }

        private void BuildConfiguredHud()
        {
            var canvas = SurvivalVisuals.Canvas(transform, "LockedBattleHud", 80);
            _hud = canvas;
            var top = SurvivalVisuals.Image(canvas, "TopPlate", new Color(0.06f, 0.08f, 0.16f, 0.82f));
            HookSkin.TrySkin(top, HookArtKeys.Header, 0.42f);
            // Same slim top row as the runner (Derek 2026-10-28): clock, small title banner, Retreat; the hero panel under it.
            Anchor(top.rectTransform, TopHudLayout.BattleTitle.X0, TopHudLayout.BattleTitle.Y0, TopHudLayout.BattleTitle.X1, TopHudLayout.BattleTitle.Y1);
            var title = HookSkin.Outlined(SurvivalVisuals.Text(top.transform, "Caption", _config!.Stage.Name.ToUpperInvariant(), 24, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 2f);
            title.fontStyle = FontStyle.Bold;
            Anchor(title.rectTransform, 0.06f, 0.36f, 0.94f, 0.94f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 14;
            title.resizeTextMaxSize = 24;
            _score = HookSkin.Outlined(SurvivalVisuals.Text(top.transform, "Score", "", 15, TextAnchor.MiddleCenter, SurvivalVisuals.Gold), 1.5f);
            Anchor(_score.rectTransform, 0.06f, 0.06f, 0.94f, 0.40f);

            _clock = HookSkin.Outlined(SurvivalVisuals.Text(canvas, "Clock", "", 28, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 2f);
            Anchor(_clock.rectTransform, TopHudLayout.Clock.X0, TopHudLayout.Clock.Y0, TopHudLayout.Clock.X1, TopHudLayout.Clock.Y1);

            var retreat = HookSkin.Button(canvas, "LockedBattleRetreat", HookArtKeys.ButtonRed, new Color(0.45f, 0.12f, 0.12f, 0.94f), 0.5f);
            Anchor(retreat.GetComponent<RectTransform>(), TopHudLayout.Retreat.X0, TopHudLayout.Retreat.Y0, TopHudLayout.Retreat.X1, TopHudLayout.Retreat.Y1);
            var label = HookSkin.Outlined(SurvivalVisuals.Text(retreat.transform, "Label", "RETREAT", 20, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.5f);
            label.fontStyle = FontStyle.Bold;
            SurvivalVisuals.Stretch(label.rectTransform);
            retreat.onClick.AddListener(() => _combat?.Retreat());

            _banner = HookSkin.Outlined(SurvivalVisuals.Text(canvas, "Banner", "", 96, TextAnchor.MiddleCenter, SurvivalVisuals.Reward), 4f);
            _banner.fontStyle = FontStyle.Bold;
            Anchor(_banner.rectTransform, 0f, 0.55f, 1f, 0.68f);
            _banner.gameObject.SetActive(false);

            // Heroes: one row each in the top-left corner panel instead of a bar beside the body (Derek 2026-10-28).
            _heroPanel = HeroHpPanel.Build(canvas);
            foreach (var f in _fighters)
            {
                if (f.Unit != null && f.Unit.Side == CampaignSide.Hero)
                {
                    _heroPanel.Add(f.Unit.Uid, f.Data.Name, "Lv " + f.Unit.Fighter.Level, f.Unit.Fighter.PortraitKey);
                }
            }

            // Enemies: the same rows mirrored into the top-right corner instead of world bars (Derek 2026-10-28).
            _enemyPanel = HeroHpPanel.Build(canvas, right: true);
            foreach (var f in _fighters)
            {
                if (f.Unit != null && f.Unit.Side != CampaignSide.Hero)
                {
                    _enemyPanel.Add(f.Unit.Uid, f.Data.Name, "Lv " + f.Unit.Fighter.Level, f.Unit.Fighter.PortraitKey);
                }
            }
        }
    }
}
