#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Survival.Domain.Campaign;
using Survival.Domain.Clock;
using Survival.Domain.Economy;
using Survival.Domain.Ids;
using Survival.Domain.Kids;
using Survival.Domain.Roster;
using Survival.Domain.Runner;
using Survival.Domain.Store;
using Survival.Domain.Theme;
using Survival.Unity.Kids;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Survival.Unity
{
    /// <summary>
    /// Runner HUD in the painted kit (pack.json keys, code-drawn fallback): title plate and distance bar with the boss
    /// at its end, kills, upgrade chips, the squad badge over the hero, an HP bar with its number over every enemy and
    /// every box (the same widget for both), rising hit numbers, call-out banners and the result panel.
    /// </summary>
    public sealed partial class RunnerLevelView
    {
        private static readonly Color Ink = new Color(0.12f, 0.07f, 0.02f, 1f);
        private static readonly Color FoeFill = new Color(1f, 0.42f, 0.32f, 1f);
        private static readonly Color HeroFill = new Color(0.36f, 0.86f, 0.42f, 1f);
        private static readonly Color BattleVillainFill = new Color(0.92f, 0.30f, 0.32f, 1f);

        private RectTransform? _hud;
        private HeroHpPanel? _heroPanel;
        private readonly List<RunnerMember> _panelHeroes = new List<RunnerMember>();
        private RectTransform? _worldUi;
        private Image? _progressFill;
        private Text? _progressText;
        private Text? _killsText;
        private Text? _dmgChip;
        private Text? _spdChip;
        private Text? _hint;
        private Text? _startHint;
        private float _startPulse;
        private RectTransform? _result;
        private RectTransform? _offerCard;
        private Text? _offerCountdownText;
        private IGameClock? _offerClock;
        private double _offerExpiresAt;
        private long _offerShownSec = -1;
        private RectTransform? _levelList;
        private RectTransform? _banner;
        private Text? _bannerText;
        private float _bannerAge = 9f;
        private readonly Dictionary<int, WorldBar> _bars = new Dictionary<int, WorldBar>();
        private readonly List<Floating> _floaters = new List<Floating>();

        /// <summary>Pick-up pop-ups in flight (<see cref="Popup"/>): rare (one per box), so made per pop-up and dropped after.</summary>
        private readonly List<PickupPopup> _popups = new List<PickupPopup>();

        private sealed class PickupPopup
        {
            public RectTransform Rt = null!;
            public CanvasGroup Group = null!;
            public Vector3 World;
            public float Age;
        }

        // Update 5: hit numbers and fighters' side bars are pooled (made with the HUD, reused all run), and HUD text
        // is only set when its value changes (no per-frame strings).
        private const int FloaterCap = 60;
        private const int FoeBarPrewarm = 40;
        private readonly Stack<Floating> _freeFloaters = new Stack<Floating>();
        private readonly Stack<WorldBar> _freeFoeBars = new Stack<WorldBar>();
        private readonly Stack<WorldBar> _freeHeroBars = new Stack<WorldBar>();
        private Canvas? _hudCanvas;
        private int _shownMetres = -1;
        private int _shownKills = -1;
        private int _shownDmg = -1;
        private int _shownSpd = -1;
        private static readonly string[] Numbers = new string[10000];
        private static readonly string[] MinusNumbers = new string[10000];

        /// <summary>A cached string for <paramref name="n"/> (hit numbers and HP numbers repeat all run).</summary>
        private static string Num(int n, bool minus = false)
        {
            if (n < 0 || n >= Numbers.Length)
            {
                return (minus ? "-" : "") + n.ToString(CultureInfo.InvariantCulture);
            }

            var table = minus ? MinusNumbers : Numbers;
            return table[n] ??= (minus ? "-" : "") + n.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class WorldBar
        {
            public RectTransform Root = null!;
            public Image Fill = null!;
            public Text Number = null!;
            public bool OnBox;
            public bool Boss;

            /// <summary>A breakable barrier's bar: always shown, like a box's, so you can judge whether to shoot it down.</summary>
            public bool Barrier;
            public float Height;
            public RectTransform? Reward;

            /// <summary>A fighter's vertical side bar (the battle's layout) rather than a box's horizontal bar.</summary>
            public bool Side;
            public bool Hero;
            public RunnerRig? Rig;
            public float HalfWidth;
            public float MeasureAge;

            /// <summary>The unit's runner scale (enemies are drawn bigger than in battle); the bar stands off by it.</summary>
            public float Scale = 1f;

            /// <summary>Fades the bar itself (a box's reward tag stays visible).</summary>
            public CanvasGroup Group = null!;
            public int LastHp = -1;
            public float SinceDamage = -1f;

            /// <summary>The HP the number shows (set only when it changes).</summary>
            public int ShownHp = int.MinValue;
            public Image? Frame;
        }

        private sealed class Floating
        {
            public RectTransform Rt = null!;
            public Text Text = null!;
            public Vector3 World;
            public float Age;
            public float Life;
            public Color Color;
            public float Pop;
        }

        private void BuildHud()
        {
            _hud = SurvivalVisuals.Canvas(transform, "RunnerHud", 60);
            _hudCanvas = _hud.GetComponent<Canvas>();
            _worldUi = new GameObject("WorldUi", typeof(RectTransform)).GetComponent<RectTransform>();
            _worldUi.SetParent(_hud, false);
            SurvivalVisuals.Stretch(_worldUi);
            // Its own (nested) canvas: the bars, badge and hit numbers move every frame, and a nested canvas keeps
            // that re-batching off the rest of the HUD.
            _worldUi.gameObject.AddComponent<Canvas>();
            _freeFloaters.Clear();
            _freeFoeBars.Clear();
            _freeHeroBars.Clear();
            _shownMetres = _shownKills = _shownDmg = _shownSpd = -1;

            // Drag anywhere to steer (under every button).
            var pad = SurvivalVisuals.Image(_hud, "DragPad", new Color(1f, 1f, 1f, 0f));
            pad.raycastTarget = true;
            SurvivalVisuals.Stretch(pad.rectTransform);
            pad.transform.SetAsFirstSibling();
            pad.gameObject.AddComponent<RunnerDragPad>().View = this;

            // Title plate + distance bar.
            var plate = HookSkin.Panel(_hud, "TitlePlate", HookArtKeys.Header, SurvivalVisuals.Panel, 0.6f);
            // A small title banner with the distance beside it on one top row (Derek 2026-10-28), the hero panel under it.
            Anchor(plate.rectTransform, TopHudLayout.RunnerTitle);
            var title = Fit(HookSkin.Outlined(SurvivalVisuals.Text(plate.transform, "Title", LevelTitle(_level), 30, TextAnchor.MiddleCenter, SurvivalVisuals.Cream)), 16, 30);
            SurvivalVisuals.Stretch(title.rectTransform);
            Pad(title.rectTransform);
            var bar = HookSkin.Bar(_hud, "Progress", out var fill);
            Anchor(bar.rectTransform, TopHudLayout.Distance);
            _progressFill = fill;
            _progressText = HookSkin.Outlined(SurvivalVisuals.Text(bar.transform, "Metres", "", 24, TextAnchor.MiddleCenter, Color.white));
            SurvivalVisuals.Stretch(_progressText.rectTransform);
            if (_level != null && _level.HasBoss)
            {
                RunnerRowDef? boss = null;
                foreach (var r in _level.Rows)
                {
                    if (r.Kind == RunnerRowKind.Boss)
                    {
                        boss = r;
                    }
                }

                // The boss is the 3D fighter on the road (Ironhowl, or Vorgath on milestone levels); the bar's end only marks where he stands.
                var face = HookSkin.Art(_hud, "BossMark", "theme_a.ui.icon_battle", FoeFill);
                face.color = new Color(1f, 0.55f, 0.5f, 1f);
                Anchor(face.rectTransform, TopHudLayout.BossMark);
                // The tag sits on the mark's lower half (the badge row is right under it).
                var tag = HookSkin.Outlined(SurvivalVisuals.Text(face.transform, "Boss", S("runner.boss", "BOSS"), 14, TextAnchor.LowerCenter, FoeFill));
                tag.rectTransform.anchorMin = new Vector2(-0.2f, -0.05f);
                tag.rectTransform.anchorMax = new Vector2(1.2f, 0.4f);
                tag.rectTransform.offsetMin = tag.rectTransform.offsetMax = Vector2.zero;
            }

            // Kills (crossed swords) and upgrade chips.
            var kills = HookSkin.Panel(_hud, "Kills", HookArtKeys.Chip, SurvivalVisuals.PanelSoft, 0.5f);
            Anchor(kills.rectTransform, TopHudLayout.Kills);
            var swords = HookSkin.Art(kills.transform, "Icon", "theme_a.ui.icon_battle", SurvivalVisuals.PinFight);
            Anchor(swords.rectTransform, 0.02f, -0.15f, 0.30f, 1.15f);
            _killsText = HookSkin.Outlined(SurvivalVisuals.Text(kills.transform, "Count", "0", 30, TextAnchor.MiddleCenter, Color.white));
            Anchor(_killsText.rectTransform, 0.30f, 0f, 0.98f, 1f);
            _dmgChip = Chip("DmgChip", RunnerHudChips.DamageLeft, "theme_a.runner.crate_weapon");
            _spdChip = Chip("SpdChip", RunnerHudChips.SpeedLeft, "theme_a.runner.crate_speed");

            // Leave (back to the village, or a fresh run on its own).
            var leave = HookSkin.Button(_hud, "Leave", HookArtKeys.ButtonRed, new Color(0.65f, 0.18f, 0.15f, 1f));
            Anchor(leave.GetComponent<RectTransform>(), TopHudLayout.Leave);
            leave.onClick.AddListener(Leave);
            var leaveText = Fit(HookSkin.Outlined(SurvivalVisuals.Text(leave.transform, "Label", S("runner.leave", "Leave"), 24, TextAnchor.MiddleCenter, Color.white)), 14, 24);
            Pad(leaveText.rectTransform);

            // No squad-count badge over the hero (Derek 2026-10-23: "I don't need the label for how many heros I have"); the
            // 10 cap stays; "Squad full!" is a pop-up at the lead now (RunnerPickupPopup), not a banner.

            _hint = HookSkin.Outlined(SurvivalVisuals.Text(_hud, "Hint", "⟵  " + S("runner.hint", "Drag or A / D to steer") + "  ⟶", 34, TextAnchor.MiddleCenter, SurvivalVisuals.Cream));
            Anchor(_hint.rectTransform, TopHudLayout.Hint);

            // While the level waits for its first input (RunnerRun.WaitingForStart): "Drag to start" on touch screens,
            // "Press A / D to start" with a keyboard; pulses gently, gone on the first steer.
            var touchFirst = Application.isMobilePlatform || (Touchscreen.current != null && Keyboard.current == null);
            var startText = touchFirst ? S("runner.start_drag", "Drag to start") : S("runner.start_press", "Press A / D to start");
            _startHint = HookSkin.Outlined(SurvivalVisuals.Text(_hud, "StartHint", startText, 44, TextAnchor.MiddleCenter, SurvivalVisuals.Gold));
            _startHint.fontStyle = FontStyle.Bold;
            _startHint.raycastTarget = false;
            Anchor(_startHint.rectTransform, 0f, 0.40f, 1f, 0.50f);
            _startHint.gameObject.SetActive(false);

            // Hero HP: a corner panel, not a bar over the hero (Derek 2026-10-28); rows join as heroes join the squad.
            _heroPanel = HeroHpPanel.Build(_hud);
            _panelHeroes.Clear();
            _panelTypes.Clear();

            var banner = HookSkin.Panel(_hud, "Banner", HookArtKeys.RibbonBlue, new Color(0.12f, 0.24f, 0.5f, 0.95f), 0.6f);
            _banner = banner.rectTransform;
            Anchor(_banner, TopHudLayout.RunnerBanner.X0, TopHudLayout.RunnerBanner.Y0, TopHudLayout.RunnerBanner.X1, TopHudLayout.RunnerBanner.Y1);
            _bannerText = HookSkin.Outlined(SurvivalVisuals.Text(_banner, "Text", "", 40, TextAnchor.MiddleCenter, Color.white));
            SurvivalVisuals.Stretch(_bannerText.rectTransform);
            _banner.gameObject.SetActive(false);

            // Pools for the world UI, filled now (under the loading screen) rather than one per hit / spawn.
            for (var i = 0; i <= FloaterCap; i++)
            {
                _freeFloaters.Push(NewFloater());
            }

            for (var i = 0; i < FoeBarPrewarm; i++)
            {
                _freeFoeBars.Push(NewSideBar(false));
            }

            // Squad slivers only when the policy draws them (heroes are in the corner panel; followers off since #86).
            var squadBars = RunnerSideBar.Shows(RunnerBarOwner.LeadHero) || RunnerSideBar.Shows(RunnerBarOwner.Follower);
            for (var i = 0; squadBars && i < RunnerRules.SquadCap; i++)
            {
                _freeHeroBars.Push(NewSideBar(true));
            }

            BuildQuakeHud();
        }

        private Text Chip(string name, float x, string iconKey)
        {
            var chip = HookSkin.Panel(_hud!, name, HookArtKeys.Chip, SurvivalVisuals.PanelSoft, 0.5f);
            // Wide enough for "+100% DMG" on a narrow phone, the text kept inside the badge's rim (Derek 2026-10-27: the
            // badge text ran past its right edge); SetChip shrinks the type if a long label still does not fit.
            Anchor(chip.rectTransform, x, TopHudLayout.BadgeY0, x + RunnerHudChips.Width, TopHudLayout.BadgeY1);
            var icon = HookSkin.Art(chip.transform, "Icon", iconKey, SurvivalVisuals.Gold);
            Anchor(icon.rectTransform, 0.0f, -0.25f, RunnerHudChips.IconTo, 1.25f);
            var t = HookSkin.Outlined(SurvivalVisuals.Text(chip.transform, "Value", "", RunnerHudChips.MaxFont, TextAnchor.MiddleCenter, Color.white));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            Anchor(t.rectTransform, RunnerHudChips.TextFrom, 0.08f, RunnerHudChips.TextTo, 0.92f);
            chip.gameObject.SetActive(false);
            return t;
        }

        private static void Anchor(RectTransform rt, TopHudLayout.Box b) => Anchor(rt, b.X0, b.Y0, b.X1, b.Y1);

        private static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Corner hero rows: a row per hero who joined; one who left the squad (fell) reads 0 and dims.</summary>
        private readonly List<RunnerSquadHp.TypeHp> _typeHp = new List<RunnerSquadHp.TypeHp>();
        private readonly List<string> _panelTypes = new List<string>();
        private static readonly string[] _typeTags = BuildTypeTags();

        private static string[] BuildTypeTags()
        {
            var tags = new string[33];
            for (var i = 0; i < tags.Length; i++)
            {
                tags[i] = "x" + i;
            }

            return tags;
        }

        /// <summary>Follower-type rows key below zero (heroes key by member id, which is never negative).</summary>
        private static int TypeKey(int index) => -1 - index;

        private void TickHeroPanel(float dt)
        {
            if (_heroPanel == null || _run == null)
            {
                return;
            }

            foreach (var m in _run.Squad)
            {
                if (m.IsHero && !_panelHeroes.Contains(m))
                {
                    _panelHeroes.Add(m);
                    _heroPanel.Add(m.Id, m.Unit.Roster, string.Empty, RunnerArtKeys.Portrait(m.Unit.Roster));
                }
            }

            foreach (var m in _panelHeroes)
            {
                var alive = _run.Member(m.Id) != null;
                _heroPanel.Set(m.Id, alive ? m.Hp : 0, m.MaxHp);
            }

            // Followers: one summed row per unit type (Derek 2026-10-28). A type with nobody left stays, dimmed at 0.
            RunnerSquadHp.ByType(_run.Squad, _typeHp);
            foreach (var t in _typeHp)
            {
                if (!_panelTypes.Contains(t.Roster))
                {
                    _panelTypes.Add(t.Roster);
                    _heroPanel.Add(TypeKey(_panelTypes.Count - 1), t.Roster, "x" + t.Count, RunnerArtKeys.Portrait(t.Roster), unit: true);
                }
            }

            for (var i = 0; i < _panelTypes.Count; i++)
            {
                int count = 0, hp = 0, max = 0;
                foreach (var t in _typeHp)
                {
                    if (t.Roster == _panelTypes[i])
                    {
                        (count, hp, max) = (t.Count, t.Hp, t.MaxHp);
                    }
                }

                var key = TypeKey(i);
                _heroPanel.SetTag(key, count < _typeTags.Length ? _typeTags[count] : "x" + count);
                _heroPanel.Set(key, hp, max > 0 ? max : 1);
            }

            _heroPanel.Tick(dt);
        }

        private void ShowHint(bool on)
        {
            if (_hint != null)
            {
                _hint.gameObject.SetActive(on && !_steered);
            }
        }

        private void TickStartHint(float dt)
        {
            if (_startHint == null || _run == null)
            {
                return;
            }

            var waiting = _run.WaitingForStart;
            if (_startHint.gameObject.activeSelf != waiting)
            {
                _startHint.gameObject.SetActive(waiting);
                _startPulse = 0f;
            }

            if (!waiting)
            {
                return;
            }

            // Gentle pulse: alpha 0.55..1 and scale 0.96..1.04, about one beat every 1.4 s (unscaled, so it pulses even paused).
            _startPulse += Time.unscaledDeltaTime;
            var k = 0.5f + (0.5f * Mathf.Sin(_startPulse * Mathf.PI * 2f / 1.4f));
            var c = _startHint.color;
            c.a = Mathf.Lerp(0.55f, 1f, k);
            _startHint.color = c;
            _startHint.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1.04f, k);
        }

        private void TickHud(float dt)
        {
            if (_run == null)
            {
                return;
            }

            TickHeroPanel(dt);
            TickStartHint(dt);

            if (_progressFill != null)
            {
                HookSkin.SetBar(_progressFill, _run.Progress, HookArtKeys.BarFillGold, SurvivalVisuals.Gold);
            }

            var metres = Mathf.FloorToInt(_run.Distance);
            if (_progressText != null && metres != _shownMetres)
            {
                _shownMetres = metres;
                _progressText.text = Num(metres) + " / " + Num(Mathf.RoundToInt(_run.Finish)) + " m";
            }

            if (_killsText != null && _run.Kills != _shownKills)
            {
                _shownKills = _run.Kills;
                _killsText.text = Num(_run.Kills);
            }

            SetChip(_dmgChip, _run.DamageMul, "runner.box.weapon", "+{0}% DMG", ref _shownDmg);
            SetChip(_spdChip, _run.RateMul, "runner.box.rate", "+{0}% SPD", ref _shownSpd);
            if (_banner != null)
            {
                _bannerAge += dt;
                var on = _bannerAge < 1.8f;
                _banner.gameObject.SetActive(on);
                if (on)
                {
                    var t = Mathf.Clamp01(_bannerAge / 0.18f);
                    _banner.localScale = Vector3.one * Mathf.LerpUnclamped(1.4f, 1f, t);
                }
            }

            TickFloaters(dt);
            TickPopups(dt);
            TickOfferCountdown();
        }

        private void TickOfferCountdown()
        {
            if (_result == null || _offerCountdownText == null || _offerClock == null || _offerExpiresAt <= 0)
            {
                return;
            }

            var left = _offerExpiresAt - _offerClock.Now;
            if (left <= 0)
            {
                _offerExpiresAt = 0;
                _offerCountdownText = null;
                if (_offerCard != null)
                {
                    _offerCard.gameObject.SetActive(false);
                }

                return;
            }

            var sec = (long)Math.Ceiling(left);
            if (sec != _offerShownSec)
            {
                _offerShownSec = sec;
                _offerCountdownText.text = Fmt("runner.defeat.time_left", "{0} left", RunnerDefeatOffer.FormatCountdown(left));
            }
        }

        private void SetChip(Text? chip, float mul, string key, string fallback, ref int shown)
        {
            if (chip == null)
            {
                return;
            }

            var on = mul > 1.0001f;
            var pct = on ? Mathf.RoundToInt((mul - 1f) * 100f) : 0;
            if (pct == shown)
            {
                return;
            }

            shown = pct;
            chip.transform.parent.gameObject.SetActive(on);
            if (on)
            {
                chip.text = Fmt(key, fallback, pct);
                FitChip(chip);
            }
        }

        /// <summary>The largest type (down to <see cref="RunnerHudChips.MinFont"/>) that keeps a chip's one-line label inside it.</summary>
        private static void FitChip(Text chip)
        {
            var room = chip.rectTransform.rect.width;
            chip.fontSize = RunnerHudChips.MaxFont;
            while (room > 0f && chip.fontSize > RunnerHudChips.MinFont && chip.preferredWidth > room)
            {
                chip.fontSize--;
            }
        }

        private void Banner(string text, Color color)
        {
            if (_banner == null || _bannerText == null)
            {
                return;
            }

            _bannerText.text = text;
            _bannerText.color = color;
            _bannerAge = 0f;
            _banner.gameObject.SetActive(true);
        }

        // ---------- world-anchored UI ----------

        private void AddBar(int id, bool onBox, float height, bool boss)
        {
            if (_worldUi == null || _bars.ContainsKey(id))
            {
                return;
            }

            // A thin strip with a small HP number. On a box it is always shown at full opacity until the box breaks
            // (RunnerSideBar.BoxAlpha), under the reward tag; fighters' bars fade in on damage (RunnerSideBar.Alpha).
            var root = new GameObject(onBox ? "BoxBar" : "FoeBar", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(_worldUi, false);
            root.sizeDelta = new Vector2(110f, 9f);
            var body = new GameObject("Body", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            body.SetParent(root, false);
            SurvivalVisuals.Stretch(body);
            var group = body.GetComponent<CanvasGroup>();
            group.alpha = onBox ? 1f : 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            var back = SurvivalVisuals.Image(body, "Back", new Color(0.05f, 0.05f, 0.08f, 0.8f));
            SurvivalVisuals.Stretch(back.rectTransform);
            var fill = SurvivalVisuals.Image(back.transform, "Fill", SurvivalVisuals.Gold);
            Anchor(fill.rectTransform, 0f, 0f, 1f, 1f);
            fill.rectTransform.offsetMin = new Vector2(1.5f, 1.5f);
            fill.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);
            var number = HookSkin.Outlined(SurvivalVisuals.Text(body, "Hp", "", 18, TextAnchor.LowerCenter, Color.white), 1.2f);
            number.rectTransform.anchorMin = new Vector2(0f, 1f);
            number.rectTransform.anchorMax = new Vector2(1f, 3.4f);
            number.rectTransform.offsetMin = number.rectTransform.offsetMax = Vector2.zero;
            var bar = new WorldBar { Root = root, Fill = fill, Number = number, OnBox = onBox, Boss = boss, Height = height, Group = group };
            if (onBox && _boxDefs.TryGetValue(id, out var def))
            {
                bar.Reward = RewardTag(root, def);
            }

            _bars[id] = bar;
        }

        /// <summary>
        /// A fighter's HP bar as the configured battle draws it (#76): vertical, beside the body on its own outer side
        /// (the hero's left, a foe's right), filling bottom to top, with the HP number on top.
        /// </summary>
        private void AddSideBar(int id, bool hero, RunnerRig rig, bool boss, float scale = 1f)
        {
            if (_worldUi == null || _bars.ContainsKey(id))
            {
                return;
            }

            RunnerHitchLog.Note(RunnerHitchLog.Counter.Bar);
            var free = hero ? _freeHeroBars : _freeFoeBars;
            WorldBar? bar = null;
            while (free.Count > 0 && (bar == null || bar.Root == null))
            {
                bar = free.Pop();
            }

            if (bar == null || bar.Root == null)
            {
                bar = NewSideBar(hero);
            }

            bar.Root.sizeDelta = new Vector2(RunnerSideBar.WidthFor(bar.Hero), RunnerSideBar.MinHeightPx);
            bar.Fill.rectTransform.anchorMax = Vector2.one;
            bar.Group.alpha = 0f;
            bar.Number.gameObject.SetActive(boss);
            bar.Boss = boss;
            bar.Height = rig.Height;
            bar.Rig = rig;
            bar.HalfWidth = RunnerSideBar.HalfWidth(rig.Height);
            bar.Scale = scale;
            bar.MeasureAge = 0f;
            bar.LastHp = -1;
            bar.SinceDamage = -1f;
            bar.ShownHp = int.MinValue;
            bar.Root.gameObject.SetActive(false);
            _bars[id] = bar;
        }

        /// <summary>A pooled side bar (inactive until <see cref="AddSideBar"/> takes it).</summary>
        private WorldBar NewSideBar(bool hero)
        {
            // The configured battle's frame and fill colours (navy hero frame / purple villain frame, green / red fill).
            var rgb = hero ? CampaignArtKeys.HeroFrameRgb : CampaignArtKeys.VillainFrameRgb;
            // Slimmed to a 6 px sliver with a 1 px frame, and faded in only while the unit is taking damage. Only the
            // boss carries a (small) HP number; fodder and the hero show the sliver alone.
            var frame = SurvivalVisuals.Image(_worldUi!, hero ? "HeroHp" : "FoeHp", new Color(rgb[0], rgb[1], rgb[2], 1f));
            var root = frame.rectTransform;
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(RunnerSideBar.WidthFor(hero), RunnerSideBar.MinHeightPx);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            var back = SurvivalVisuals.Image(root, "Back", new Color(0.05f, 0.05f, 0.08f, 0.85f));
            Anchor(back.rectTransform, 0f, 0f, 1f, 1f);
            back.rectTransform.offsetMin = new Vector2(1f, 1f);
            back.rectTransform.offsetMax = new Vector2(-1f, -1f);
            var fill = SurvivalVisuals.Image(back.transform, "Fill", hero ? HeroFill : BattleVillainFill);
            Anchor(fill.rectTransform, 0f, 0f, 1f, 1f);
            var number = HookSkin.Outlined(SurvivalVisuals.Text(root, "Hp", "", 18, TextAnchor.LowerCenter, Color.white), 1.2f);
            var nrt = number.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 0f);
            nrt.sizeDelta = new Vector2(110f, 24f);
            nrt.anchoredPosition = new Vector2(0f, 3f);
            number.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return new WorldBar { Root = root, Fill = fill, Number = number, Side = true, Hero = hero, Group = group, Frame = frame };
        }

        /// <summary>Stand a side bar beside its fighter: foot from the battle's layout, height from the projected body.</summary>
        private bool PlaceSideBar(WorldBar bar, Vector3 origin, float fraction)
        {
            var scale = bar.Rig != null ? LockedBattleRoster.BattleScaleOf(bar.Rig.Data) * bar.Scale : 1f;
            var (dx, dz) = RunnerSideBar.WorldOffset(bar.Hero, bar.HalfWidth, scale);
            var (bottom, top) = RunnerSideBar.Span(bar.Height);
            var foot = new Vector3(origin.x + dx, 0f, origin.z + dz);
            var low = _cam!.WorldToScreenPoint(foot + (Vector3.up * bottom));
            var high = _cam.WorldToScreenPoint(foot + (Vector3.up * top));
            if (low.z <= 0.1f || high.z <= 0.1f)
            {
                return false;
            }

            var k = _hudCanvas != null && _hudCanvas.scaleFactor > 0f ? _hudCanvas.scaleFactor : 1f;
            var height = RunnerSideBar.HeightPx(Mathf.Abs(high.y - low.y) / k);
            bar.Root.anchorMin = bar.Root.anchorMax = Vector2.zero;
            bar.Root.anchoredPosition = new Vector2((low.x + high.x) * 0.5f / k, (((low.y + high.y) * 0.5f) / k) - (height * 0.5f));
            bar.Root.sizeDelta = new Vector2(RunnerSideBar.WidthFor(bar.Hero), height);
            bar.Fill.rectTransform.anchorMax = new Vector2(1f, Mathf.Max(0.001f, fraction));
            return low.x > -200f && low.x < Screen.width + 200f && low.y > -200f && low.y < Screen.height + 200f;
        }

        private static readonly List<Renderer> MeasureScratch = new List<Renderer>();

        /// <summary>Widest sideways reach of the rendered body, measured over its first second (the battle does the same).</summary>
        private static void MeasureBar(WorldBar bar)
        {
            if (bar.Rig == null || bar.Rig.Host == null || bar.MeasureAge > 1f)
            {
                return;
            }

            bar.MeasureAge += Time.deltaTime;
            var origin = bar.Rig.Slot.position;
            var widest = 0f;
            bar.Rig.Host.GetComponentsInChildren(false, MeasureScratch);
            foreach (var r in MeasureScratch)
            {
                if (!r.enabled || (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)))
                {
                    continue;
                }

                var bb = r.bounds;
                widest = Mathf.Max(widest, Mathf.Abs(bb.min.x - origin.x), Mathf.Abs(bb.max.x - origin.x));
            }

            bar.HalfWidth = Mathf.Max(bar.HalfWidth, Mathf.Min(widest, 2.5f));
        }

        /// <summary>What a box pays, drawn over its bar: hero portrait + "+3", or the upgrade %.</summary>
        private RectTransform RewardTag(RectTransform bar, RunnerBoxDef def)
        {
            var tag = HookSkin.Panel(bar, "Reward", HookArtKeys.Plate, new Color(0.12f, 0.2f, 0.36f, 0.95f), 0.4f).rectTransform;
            // Fixed size above the (thin, often hidden) bar, clear of the HP number.
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1f);
            tag.pivot = new Vector2(0.5f, 0f);
            tag.sizeDelta = new Vector2(150f, 40f);
            tag.anchoredPosition = new Vector2(0f, 26f);
            string label;
            string icon;
            switch (def.Kind)
            {
                case RunnerBoxKind.Weapon:
                    label = Fmt("runner.box.weapon", "+{0}% DMG", Mathf.RoundToInt(def.Amount * 100f));
                    icon = "theme_a.runner.crate_weapon";
                    break;
                case RunnerBoxKind.Rate:
                    label = Fmt("runner.box.rate", "+{0}% SPD", Mathf.RoundToInt(def.Amount * 100f));
                    icon = "theme_a.runner.crate_speed";
                    break;
                case RunnerBoxKind.Range:
                    label = Fmt("runner.box.range", "+{0}% RNG", Mathf.RoundToInt(def.Amount * 100f));
                    icon = "theme_a.runner.crate_weapon";
                    break;
                case RunnerBoxKind.Heal:
                    label = Fmt("runner.box.heal", "+{0}% HP", Mathf.RoundToInt(def.Amount * 100f));
                    icon = "theme_a.runner.crate_speed";
                    break;
                default:
                {
                    // The unit itself stands caged on the box in 3D (see BuildBox); the tag only says how many.
                    label = def.Kind == RunnerBoxKind.Hero ? HeroName(def.Unit) : Fmt("runner.box.followers", "+{0}", def.Count) + " " + HeroName(def.Unit);
                    icon = string.Empty;
                    break;
                }
            }

            var textLeft = 0.04f;
            if (icon.Length > 0)
            {
                var art = HookSkin.Art(tag, "Icon", icon, SurvivalVisuals.Gold);
                Anchor(art.rectTransform, -0.05f, -0.15f, 0.38f, 1.15f);
                textLeft = 0.36f;
            }

            var text = HookSkin.Outlined(SurvivalVisuals.Text(tag, "Text", label, 24, TextAnchor.MiddleCenter, RewardColor(def.Kind, SurvivalVisuals.Reward)));
            Anchor(text.rectTransform, textLeft, 0f, 0.96f, 1f);
            return tag;
        }

        private void RemoveBar(int id)
        {
            if (_bars.TryGetValue(id, out var bar))
            {
                _bars.Remove(id);
                ReleaseBar(bar);
            }
        }

        /// <summary>A fighter's side bar back to its pool; a box bar (with its reward tag) is destroyed.</summary>
        private void ReleaseBar(WorldBar bar)
        {
            if (bar.Root == null)
            {
                return;
            }

            if (bar.Side)
            {
                bar.Rig = null;
                bar.Root.gameObject.SetActive(false);
                (bar.Hero ? _freeHeroBars : _freeFoeBars).Push(bar);
                return;
            }

            Destroy(bar.Root.gameObject);
        }

        private void PlaceWorldUi()
        {
            if (_cam == null || _run == null || _hud == null)
            {
                return;
            }

            foreach (var pair in _bars)
            {
                var bar = pair.Value;
                Vector3 at;
                float fraction;
                int hp;
                if (bar.OnBox)
                {
                    var b = _run.Box(pair.Key);
                    if (b == null)
                    {
                        continue;
                    }

                    at = new Vector3(b.X, bar.Height + 0.25f, b.Z);
                    fraction = b.HpFraction;
                    hp = b.Hp;
                    // Boxes always show their bar (and HP number) until they break, so you can judge which to shoot.
                    bar.Group.alpha = RunnerSideBar.BoxAlpha(hp);
                }
                else if (bar.Barrier)
                {
                    var b = _run.Barrier(pair.Key);
                    if (b == null)
                    {
                        continue;
                    }

                    at = new Vector3(b.X, bar.Height + 0.25f, b.Z);
                    fraction = b.HpFraction;
                    hp = b.Hp;
                    bar.Group.alpha = 1f;
                }
                else if (bar.Side)
                {
                    Vector3 origin;
                    if (bar.Hero)
                    {
                        var m = _run.Member(pair.Key);
                        if (m == null)
                        {
                            continue;
                        }

                        origin = new Vector3(m.X, 0f, m.Z);
                        fraction = m.HpFraction;
                        hp = m.Hp;
                        // Squad bars are always on (followers' HP must read); enemies' fade in on damage.
                        bar.Group.alpha = RunnerSideBar.SquadAlpha(hp);
                    }
                    else
                    {
                        var f = _run.Foe(pair.Key);
                        if (f == null)
                        {
                            continue;
                        }

                        origin = new Vector3(f.X, 0f, f.Z);
                        fraction = f.HpFraction;
                        hp = f.Hp;
                        FadeBar(bar, hp, f.MaxHp);
                    }

                    MeasureBar(bar);
                    var shown = bar.Group.alpha > 0.001f && (bar.Rig == null || !bar.Rig.Dead) && PlaceSideBar(bar, origin, fraction);
                    bar.Root.gameObject.SetActive(shown);
                    if (bar.Boss && hp != bar.ShownHp)
                    {
                        bar.ShownHp = hp;
                        bar.Number.text = Num(hp);
                    }

                    continue;
                }
                else
                {
                    var f = _run.Foe(pair.Key);
                    if (f == null)
                    {
                        continue;
                    }

                    at = new Vector3(f.X, bar.Height + 0.3f, f.Z);
                    fraction = f.HpFraction;
                    hp = f.Hp;
                }

                var visible = Place(bar.Root, at);
                bar.Root.gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                bar.Fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.001f, fraction), 1f);
                if (hp != bar.ShownHp)
                {
                    bar.ShownHp = hp;
                    bar.Number.text = Num(hp);
                }
            }

            foreach (var f in _floaters)
            {
                Place(f.Rt, f.World + (Vector3.up * (f.Age * 1.4f)));
            }

            foreach (var p in _popups)
            {
                if (p.Rt != null)
                {
                    Place(p.Rt, p.World + (Vector3.up * RunnerPickupPopup.Height(p.Age)));
                }
            }
        }

        /// <summary>
        /// A quick pick-up pop-up (<see cref="RunnerPickupPopup"/>): a small icon + label that rises from the box where it
        /// was granted and fades in under a second. Replaces the old screen banner for boxes and "squad full".
        /// </summary>
        private void Popup(RunnerPopupSpec spec, Color color)
        {
            if (_worldUi == null)
            {
                return;
            }

            var a0 = spec.UnitArg == 0 ? HeroName(spec.Arg0) : spec.Arg0;
            var a1 = spec.UnitArg == 1 ? HeroName(spec.Arg1) : spec.Arg1;
            var label = spec.Arg1.Length > 0 ? Fmt(spec.Key, spec.Fallback, a0, a1) : Fmt(spec.Key, spec.Fallback, a0);
            var root = new GameObject("Popup", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(_worldUi, false);
            root.sizeDelta = new Vector2(260f, 52f);
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var textLeft = 0f;
            if (spec.IconKey.Length > 0)
            {
                var icon = HookSkin.Art(root, "Icon", spec.IconKey, SurvivalVisuals.Gold);
                icon.raycastTarget = false;
                Anchor(icon.rectTransform, 0f, -0.1f, 0.22f, 1.1f);
                textLeft = 0.2f;
            }

            var text = HookSkin.Outlined(SurvivalVisuals.Text(root, "Text", label, RunnerPickupPopup.TextSize, TextAnchor.MiddleLeft, color));
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Anchor(text.rectTransform, textLeft + 0.02f, 0f, 1f, 1f);
            var p = new PickupPopup { Rt = root, Group = group, World = new Vector3(spec.X, 0f, spec.Z), Age = 0f };
            Place(root, p.World + (Vector3.up * RunnerPickupPopup.Height(0f)));
            _popups.Add(p);
        }

        private void TickPopups(float dt)
        {
            for (var i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Age += dt;
                if (p.Rt == null || p.Age >= RunnerPickupPopup.LifeSeconds)
                {
                    if (p.Rt != null)
                    {
                        Destroy(p.Rt.gameObject);
                    }

                    _popups.RemoveAt(i);
                    continue;
                }

                p.Group.alpha = RunnerPickupPopup.Alpha(p.Age);
                p.Rt.localScale = Vector3.one * RunnerPickupPopup.Scale(p.Age);
            }
        }

        private void ClearPopups()
        {
            foreach (var p in _popups)
            {
                if (p.Rt != null)
                {
                    Destroy(p.Rt.gameObject);
                }
            }

            _popups.Clear();
        }

        /// <summary>Hidden at full HP; in on a hit, held while hits land, faded out two seconds after the last one.</summary>
        private static void FadeBar(WorldBar bar, int hp, int maxHp)
        {
            if (bar.LastHp >= 0 && hp < bar.LastHp)
            {
                bar.SinceDamage = 0f;
            }
            else if (bar.SinceDamage >= 0f)
            {
                bar.SinceDamage += Time.deltaTime;
            }

            bar.LastHp = hp;
            bar.Group.alpha = RunnerSideBar.Alpha(hp, maxHp, bar.SinceDamage);
        }

        /// <summary>Put a HUD rect over a world point; false when it is behind the camera or off screen.</summary>
        private bool Place(RectTransform rt, Vector3 world)
        {
            var sp = _cam!.WorldToScreenPoint(world);
            if (sp.z <= 0.1f)
            {
                return false;
            }

            var scale = _hudCanvas != null && _hudCanvas.scaleFactor > 0f ? _hudCanvas.scaleFactor : 1f;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
            return sp.x > -200f && sp.x < Screen.width + 200f && sp.y > -100f && sp.y < Screen.height + 100f;
        }

        private void HitNumber(Vector3 world, int amount, bool big, bool onBox, bool onHero = false)
        {
            var color = onHero ? new Color(1f, 0.35f, 0.3f, 1f) : big ? new Color(1f, 0.85f, 0.25f, 1f) : onBox ? new Color(1f, 0.93f, 0.7f, 1f) : Color.white;
            Floater(world, Num(amount, onHero), color, big ? 50 : 36);
        }

        private void Floater(Vector3 world, string text, Color color, int size)
        {
            if (_worldUi == null || _floaters.Count > FloaterCap)
            {
                return;
            }

            RunnerHitchLog.Note(RunnerHitchLog.Counter.Floater);
            Floating? f = null;
            while (_freeFloaters.Count > 0 && (f == null || f.Rt == null))
            {
                f = _freeFloaters.Pop();
            }

            if (f == null || f.Rt == null)
            {
                f = NewFloater();
            }

            f.Text.text = text;
            f.Text.fontSize = size;
            f.Text.color = color;
            f.Rt.localScale = Vector3.one;
            var jitter = new Vector3(UnityEngine.Random.Range(-0.35f, 0.35f), 0f, 0f);
            f.World = world + jitter;
            f.Age = 0f;
            f.Life = 0.85f;
            f.Color = color;
            f.Pop = 1f;
            f.Rt.gameObject.SetActive(true);
            _floaters.Add(f);
        }

        /// <summary>A pooled hit number (inactive until <see cref="Floater"/> takes it).</summary>
        private Floating NewFloater()
        {
            var t = HookSkin.Outlined(SurvivalVisuals.Text(_worldUi!, "Hit", "", 36, TextAnchor.MiddleCenter, Color.white));
            t.rectTransform.sizeDelta = new Vector2(220f, 70f);
            t.gameObject.SetActive(false);
            return new Floating { Rt = t.rectTransform, Text = t };
        }

        private void ReleaseFloater(Floating f)
        {
            if (f.Rt == null)
            {
                return;
            }

            f.Rt.gameObject.SetActive(false);
            _freeFloaters.Push(f);
        }

        private void TickFloaters(float dt)
        {
            for (var i = _floaters.Count - 1; i >= 0; i--)
            {
                var f = _floaters[i];
                f.Age += dt;
                if (f.Rt == null || f.Age >= f.Life)
                {
                    ReleaseFloater(f);
                    _floaters.RemoveAt(i);
                    continue;
                }

                var u = f.Age / f.Life;
                f.Rt.localScale = Vector3.one * (1f + (0.5f * Mathf.Max(0f, 1f - (f.Age / 0.12f))));
                var c = f.Color;
                c.a = 1f - (u * u * u);
                f.Text.color = c;
            }
        }

        private void ClearFloaters()
        {
            ClearPopups();
            foreach (var f in _floaters)
            {
                ReleaseFloater(f);
            }

            _floaters.Clear();
            foreach (var b in _bars.Values)
            {
                ReleaseBar(b);
            }

            _bars.Clear();
        }

        // ---------- result ----------

        private void HideResult()
        {
            _offerCard = null;
            _offerCountdownText = null;
            _offerClock = null;
            _offerExpiresAt = 0;
            _offerShownSec = -1;
            if (_result != null)
            {
                Destroy(_result.gameObject);
                _result = null;
            }
        }

        private void ShowResult(RunnerResult result, RewardBundle bundle, bool saved)
        {
            HideResult();
            if (_hud == null)
            {
                return;
            }

            var dim = SurvivalVisuals.Image(_hud, "RunnerResult", new Color(0.02f, 0.03f, 0.05f, 0.78f));
            dim.raycastTarget = true;
            SurvivalVisuals.Stretch(dim.rectTransform);
            _result = dim.rectTransform;
            if (result.Won)
            {
                var rays = HookSkin.Art(_result, "Rays", HookArtKeys.FxRays, new Color(1f, 0.85f, 0.4f, 0.3f));
                Anchor(rays.rectTransform, -0.2f, 0.42f, 1.2f, 1.02f);
                rays.color = new Color(1f, 0.92f, 0.6f, 0.75f);
                rays.gameObject.AddComponent<RunnerSpin>();
            }

            var panel = HookSkin.Panel(_result, "Panel", HookArtKeys.Panel, SurvivalVisuals.InspectFill, 1f);
            if (result.Won)
            {
                Anchor(panel.rectTransform, 0.06f, 0.16f, 0.94f, 0.79f);
            }
            else
            {
                Anchor(panel.rectTransform, 0.05f, 0.09f, 0.95f, 0.86f);
            }

            var ribbon = HookSkin.Panel(panel.transform, "Ribbon", result.Won ? HookArtKeys.RibbonBlue : HookArtKeys.RibbonRed, result.Won ? new Color(0.15f, 0.3f, 0.6f, 1f) : new Color(0.55f, 0.15f, 0.12f, 1f), 0.7f);
            if (result.Won)
            {
                Anchor(ribbon.rectTransform, -0.06f, 0.86f, 1.06f, 1.04f);
            }
            else
            {
                Anchor(ribbon.rectTransform, -0.06f, 0.90f, 1.06f, 1.03f);
            }

            var title = HookSkin.Outlined(SurvivalVisuals.Text(ribbon.transform, "Title", result.Won ? S("runner.victory", "VICTORY!") : S("runner.defeat", "DEFEAT"), 64, TextAnchor.MiddleCenter, result.Won ? new Color(1f, 0.9f, 0.45f, 1f) : Color.white));
            SurvivalVisuals.Stretch(title.rectTransform);

            var rows = new[]
            {
                (S("runner.result.kills", "Enemies defeated"), result.Kills.ToString(CultureInfo.InvariantCulture)),
                (S("runner.result.boxes", "Boxes broken"), result.BoxesBroken + " / " + (result.BoxesBroken + result.BoxesMissed + (_run?.Boxes.Count ?? 0))),
                (S("runner.result.squad", "Biggest squad"), (result.FollowersPeak + 1).ToString(CultureInfo.InvariantCulture) + " / " + RunnerRules.SquadCap.ToString(CultureInfo.InvariantCulture)),
                (S("runner.result.distance", "Distance"), Mathf.FloorToInt(result.Distance) + " m")
            };
            // Cream labels and gold values with a dark outline: readable on the navy panel, like the painted UI.
            for (var i = 0; i < rows.Length; i++)
            {
                var y = result.Won ? 0.79f - (i * 0.07f) : 0.855f - (i * 0.052f);
                var halfH = result.Won ? 0.032f : 0.023f;
                var k = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel.transform, "Stat" + i, rows[i].Item1, result.Won ? 36 : 30, TextAnchor.MiddleLeft, SurvivalVisuals.Cream)), 18, result.Won ? 36 : 30);
                Anchor(k.rectTransform, 0.08f, y - halfH, 0.64f, y + halfH);
                var v = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel.transform, "Value" + i, rows[i].Item2, result.Won ? 38 : 32, TextAnchor.MiddleRight, ValueGold)), 18, result.Won ? 38 : 32);
                v.fontStyle = FontStyle.Bold;
                Anchor(v.rectTransform, 0.64f, y - halfH, 0.92f, y + halfH);
            }

            if (!result.Won)
            {
                BuildDefeatOfferSection(panel.transform, result);
            }

            // Rewards on a win only (kills + boxes + win gold, hero shards); a defeat shows none, just Retry + optional power-up offer.
            var rewards = result.Won ? bundle.AsRows() : new Dictionary<string, int>();
            var x = 0.5f - ((rewards.Count - 1) * 0.16f);
            foreach (var pair in rewards)
            {
                var slot = HookSkin.Panel(panel.transform, "Reward", HookArtKeys.Plate, SurvivalVisuals.RowFill, 0.5f);
                Anchor(slot.rectTransform, x - 0.14f, 0.375f, x + 0.14f, 0.52f);
                var icon = HookSkin.ResIcon(slot.transform, "Icon", pair.Key, SurvivalVisuals.Gold, pair.Key == SurvIds.ResSoft ? "G" : "S");
                Anchor(icon.rectTransform, 0.2f, 0.38f, 0.8f, 0.98f);
                var amount = HookSkin.Outlined(SurvivalVisuals.Text(slot.transform, "Amount", "+" + pair.Value.ToString("N0", CultureInfo.InvariantCulture), 32, TextAnchor.MiddleCenter, Color.white));
                Anchor(amount.rectTransform, 0f, 0.02f, 1f, 0.4f);
                x += 0.32f;
            }

            if (!RunnerHandoff.FromPlay && result.Won)
            {
                var note = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel.transform, "Saved", saved ? S("runner.result.saved", "Rewards saved") : "Open from the village to keep rewards", 24, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.5f), 16, 24);
                Anchor(note.rectTransform, 0.05f, 0.29f, 0.95f, 0.325f);
            }

            // Top row: the way on (Next level, green) and Retry after a loss (blue). Bottom row: Village (green), back
            // to the village. A won level is beaten for good (no going back). No Levels button at the end of a run (Derek
            // 2026-11-16); it stays only as the exit when the runner was opened outside Play (no village to return to).
            var primary = new List<(string Name, string Label, string Key, UnityEngine.Events.UnityAction Act)>();
            var next = OpenNext;
            if (result.Won && next != null)
            {
                var n = next.Number;
                primary.Add(("Next", S("runner.next", "Next level"), HookArtKeys.ButtonGreen, () => PlayLevel(n)));
            }

            if (_catalog != null && RunnerProgress.CanRetry(_unlocked, result.Number, result.Won, _catalog.Levels.Count))
            {
                primary.Add(("Retry", S("runner.retry", "Retry"), HookArtKeys.ButtonBlue, Retry));
            }

            var secondary = new List<(string Name, string Label, string Key, UnityEngine.Events.UnityAction Act)>();
            if (RunnerHandoff.FromPlay)
            {
                secondary.Add(("Village", S("runner.village", "Village"), HookArtKeys.ButtonGreen, Leave));
            }
            else
            {
                secondary.Add(("Levels", S("runner.levels", "Levels"), HookArtKeys.ButtonBlue, ShowLevelList));
            }
            ButtonRow(panel.transform, primary, 0.165f, 0.28f);
            ButtonRow(panel.transform, secondary, primary.Count > 0 ? 0.035f : 0.165f, primary.Count > 0 ? 0.15f : 0.28f);

            if (result.Won && next != null && next.Number > result.Number)
            {
                var unlocked = HookSkin.Outlined(SurvivalVisuals.Text(panel.transform, "Unlocked", Fmt("runner.unlocked", "Level {0} unlocked: {1}", next.Number, LevelName(next)), 26, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.45f, 1f)));
                Fit(unlocked, 16, 26);
                Anchor(unlocked.rectTransform, 0.05f, 0.325f, 0.95f, 0.365f);
            }

            _result.localScale = Vector3.one;
        }

        private void BuildDefeatOfferSection(Transform panel, RunnerResult result)
        {
            if (_catalog == null || _level == null)
            {
                return;
            }

            var shop = RunnerHandoff.PowerPacks;
            var plan = RunnerDefeatOffer.Plan(_catalog, _level, result, _loadout, _requiredPower, shop, KidSafety.Policy);
            var nearText = NearMissMessage(plan.NearMiss);
            var gapText = PowerGapMessage(plan);
            if (nearText.Length > 0)
            {
                var near = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel, "NearMiss", nearText, 24, TextAnchor.MiddleCenter, ValueGold), 1.4f), 14, 24);
                near.fontStyle = FontStyle.Bold;
                Anchor(near.rectTransform, 0.06f, 0.615f, 0.94f, 0.67f);
                var gap = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel, "PowerGap", gapText, 22, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.3f), 12, 22);
                Anchor(gap.rectTransform, 0.06f, 0.555f, 0.94f, 0.613f);
            }
            else
            {
                var gap = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel, "PowerGap", gapText, 24, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.3f), 13, 24);
                Anchor(gap.rectTransform, 0.06f, 0.57f, 0.94f, 0.665f);
            }

            var freeMsg = S("runner.defeat.losses_free", "Losses are free \u2014 War Banners are only spent on a win");
            if (plan.Offer == null || shop == null)
            {
                var note = Fit(HookSkin.Outlined(SurvivalVisuals.Text(panel, "LossesFree", freeMsg, 22, TextAnchor.MiddleCenter, new Color(0.75f, 0.95f, 0.78f, 1f)), 1.3f), 13, 22);
                Anchor(note.rectTransform, 0.06f, 0.41f, 0.94f, 0.50f);
                return;
            }

            var row = plan.Offer;
            var card = HookSkin.Panel(panel, "DefeatOffer", HookArtKeys.Plate,
                plan.IsBreakthrough ? new Color(0.24f, 0.22f, 0.44f, 0.98f) : new Color(0.14f, 0.22f, 0.40f, 0.96f), 0.5f);
            _offerCard = card.rectTransform;
            Anchor(_offerCard, 0.05f, 0.295f, 0.95f, 0.545f);
            Ornaments.Frame(card.transform, plan.IsBreakthrough ? Ornaments.Gold : Ornaments.Bronze, 2f);

            var packTitle = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferTitle", S(row.Offer.Id + ".title", row.Offer.Id), 24, TextAnchor.MiddleLeft,
                plan.IsBreakthrough ? ValueGold : SurvivalVisuals.Cream), 1.4f), 14, 24);
            packTitle.fontStyle = FontStyle.Bold;
            Anchor(packTitle.rectTransform, 0.04f, 0.68f, 0.62f, 0.96f);

            if (plan.IsBreakthrough && plan.CountdownSeconds > 0)
            {
                var timer = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferTimer",
                    Fmt("runner.defeat.time_left", "{0} left", RunnerDefeatOffer.FormatCountdown(plan.CountdownSeconds)),
                    20, TextAnchor.MiddleRight, new Color(1f, 0.78f, 0.35f, 1f)), 1.3f), 12, 20);
                timer.fontStyle = FontStyle.Bold;
                Anchor(timer.rectTransform, 0.63f, 0.68f, 0.96f, 0.96f);
                _offerCountdownText = timer;
                _offerClock = shop.Campaign.Clock;
                _offerExpiresAt = shop.Campaign.BreakthroughUntil;
                _offerShownSec = (long)Math.Ceiling(plan.CountdownSeconds);
            }
            else if (plan.ShowSalesTag && plan.IsBreakthrough)
            {
                var badge = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferTag", S("offer.tag.limited", "LIMITED"), 20, TextAnchor.MiddleRight, ValueGold), 1.3f), 12, 20);
                badge.fontStyle = FontStyle.Bold;
                Anchor(badge.rectTransform, 0.63f, 0.68f, 0.96f, 0.96f);
            }
            else if (plan.ShowSalesTag && row.BonusLabel.Length > 0)
            {
                var bonus = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferValue",
                    row.BonusLabel + " " + S("store.power_packs.value_word", "VALUE"),
                    20, TextAnchor.MiddleRight, HeroFill), 1.3f), 12, 20);
                bonus.fontStyle = FontStyle.Bold;
                Anchor(bonus.rectTransform, 0.63f, 0.68f, 0.96f, 0.96f);
            }

            var grantsSummary = FormatOfferGrants(row.Grants);
            if (plan.IsBreakthrough)
            {
                var note = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferNote",
                    S("runner.defeat.breakthrough_note", "One-time offer \u2014 built to clear Levels 31\u201333"),
                    16, TextAnchor.MiddleLeft, new Color(1f, 0.92f, 0.72f, 1f)), 1.1f), 10, 16);
                Anchor(note.rectTransform, 0.04f, 0.50f, 0.96f, 0.67f);
                var contents = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferGrants", grantsSummary, 17, TextAnchor.MiddleLeft, SurvivalVisuals.Cream), 1.1f), 10, 17);
                Anchor(contents.rectTransform, 0.04f, 0.31f, 0.96f, 0.49f);
            }
            else
            {
                var contents = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferGrants", grantsSummary, 19, TextAnchor.MiddleLeft, SurvivalVisuals.Cream), 1.1f), 11, 19);
                Anchor(contents.rectTransform, 0.04f, 0.33f, 0.96f, 0.66f);
            }

            var statusText = Fit(HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "OfferStatus", freeMsg, 15, TextAnchor.MiddleLeft, new Color(0.75f, 0.95f, 0.78f, 1f)), 1.1f), 10, 15);
            Anchor(statusText.rectTransform, 0.04f, 0.04f, 0.59f, 0.30f);

            var buyBtn = HookSkin.Button(card.transform, "BuyOffer", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.5f);
            Anchor(buyBtn.GetComponent<RectTransform>(), 0.61f, 0.04f, 0.96f, 0.31f);
            var buyLabel = Fit(HookSkin.Outlined(SurvivalVisuals.Text(buyBtn.transform, "Label", shop.PriceLabel(row), 22, TextAnchor.MiddleCenter, Color.white), 1.4f), 13, 22);
            buyLabel.fontStyle = FontStyle.Bold;
            Pad(buyLabel.rectTransform);
            buyBtn.gameObject.AddComponent<PressSquash>();

            var offerId = row.Offer.Id;
            var hasBanner = row.Grant(SurvIds.ResRunnerBoost) > 0 || RunnerBanner.Active(shop.Campaign, RunnerHandoff.PendingBannerSpends);
            buyBtn.onClick.AddListener(() =>
            {
                buyBtn.interactable = false;
                shop.Buy(offerId, outcome =>
                {
                    if (outcome.Ok)
                    {
                        RunnerHandoff.SaveNow?.Invoke();
                        RefreshLoadout();
                        _offerExpiresAt = 0;
                        if (_offerCountdownText != null)
                        {
                            _offerCountdownText.gameObject.SetActive(false);
                            _offerCountdownText = null;
                        }

                        buyLabel.text = S("store.power_packs.bought", "Bought!");
                        statusText.text = hasBanner
                            ? S("runner.defeat.bought_banner", "Bought! War Banner active \u2014 tap Retry")
                            : S("runner.defeat.bought", "Bought! Tap Retry");
                        statusText.color = HeroFill;
                    }
                    else
                    {
                        buyBtn.interactable = true;
                        statusText.text = S("store.power_packs.failed", "Purchase failed");
                        statusText.color = FoeFill;
                    }
                });
            });
        }

        private string NearMissMessage(RunnerNearMiss near)
        {
            switch (near.Kind)
            {
                case RunnerNearMissKind.BossFight:
                    return near.BossHpLeftPct <= 50
                        ? Fmt("runner.defeat.near_boss_fight", "So close! The boss had only {0}% HP left", near.BossHpLeftPct)
                        : Fmt("runner.defeat.reached_boss", "You reached the boss ({0}% HP left)", near.BossHpLeftPct);
                case RunnerNearMissKind.NearBoss:
                    return Fmt("runner.defeat.near_boss", "Almost to the boss \u2014 only {0} m away!", near.MetresToGoal);
                case RunnerNearMissKind.NearFinish:
                    return Fmt("runner.defeat.near_finish", "So close! You reached {0}% ({1} m from the finish)!", near.ProgressPct, near.MetresToGoal);
                default:
                    return "";
            }
        }

        private string PowerGapMessage(RunnerDefeatPlan plan)
        {
            var pct = Mathf.RoundToInt((float)plan.BoostDamagePct);
            if (plan.ShortfallPct > 0)
            {
                return plan.BannerActive
                    ? Fmt("runner.defeat.short_with_banner", "Your squad was {0}% short even with a War Banner \u2014 boost heroes with Hero Tomes", plan.ShortfallPct)
                    : Fmt("runner.defeat.short_banner", "Your squad was {0}% short \u2014 a War Banner adds +{1}% damage and HP", plan.ShortfallPct, pct);
            }

            return plan.BannerActive
                ? S("runner.defeat.close_tip", "Your squad is strong enough \u2014 dodge hazards or train heroes for extra margin")
                : Fmt("runner.defeat.boost_tip", "A War Banner adds +{0}% damage and HP to help clear this run", pct);
        }

        private string FormatOfferGrants(IReadOnlyDictionary<string, int> grants)
        {
            var sb = new StringBuilder();
            foreach (var pair in grants)
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(" \u00b7 ");
                }

                var amount = string.Equals(pair.Key, SurvIds.ResSpeedupM, StringComparison.Ordinal)
                    ? SurvivalCampaignView.FormatMinutes(pair.Value)
                    : Survival.Domain.World.ChipWallet.FormatCompact(pair.Value);
                sb.Append('+').Append(amount).Append(' ').Append(S(pair.Key + ".name", pair.Key));
            }

            return sb.ToString();
        }

        private string LevelName(RunnerLevelDef level) => S(level.Title, level.DisplayName.Length > 0 ? level.DisplayName : "Runner");

        /// <summary>"3 · Mirefen Causeway".</summary>
        private string LevelTitle(RunnerLevelDef? level) =>
            level == null ? S("runner.title", "Runner") : level.Number.ToString(CultureInfo.InvariantCulture) + " · " + LevelName(level);

        private void HideLevelList()
        {
            if (_levelList != null)
            {
                Destroy(_levelList.gameObject);
                _levelList = null;
            }
        }

        /// <summary>
        /// A simple level list over the result screen: beaten levels show as completed (never playable again), only the
        /// next unbeaten level has a play button, the rest show a lock.
        /// </summary>
        private void ShowLevelList()
        {
            HideLevelList();
            if (_hud == null || _catalog == null)
            {
                return;
            }

            var dim = SurvivalVisuals.Image(_hud, "RunnerLevels", new Color(0.02f, 0.03f, 0.05f, 0.86f));
            dim.raycastTarget = true;
            SurvivalVisuals.Stretch(dim.rectTransform);
            _levelList = dim.rectTransform;
            var panel = HookSkin.Panel(_levelList, "Panel", HookArtKeys.Panel, SurvivalVisuals.InspectFill, 1f);
            Anchor(panel.rectTransform, 0.05f, 0.14f, 0.95f, 0.86f);
            var ribbon = HookSkin.Panel(panel.transform, "Ribbon", HookArtKeys.RibbonBlue, new Color(0.15f, 0.3f, 0.6f, 1f), 0.7f);
            Anchor(ribbon.rectTransform, -0.04f, 0.9f, 1.04f, 1.03f);
            var title = HookSkin.Outlined(SurvivalVisuals.Text(ribbon.transform, "Title", S("runner.levels", "Levels"), 52, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.45f, 1f)));
            SurvivalVisuals.Stretch(title.rectTransform);

            const int cols = 3;
            var levels = _catalog.Levels;
            var rows = (levels.Count + cols - 1) / cols;
            var cellH = 0.74f / Mathf.Max(1, rows);
            for (var i = 0; i < levels.Count; i++)
            {
                var level = levels[i];
                var open = RunnerProgress.CanStart(_unlocked, level.Number, levels.Count);
                var beaten = RunnerProgress.IsBeaten(_unlocked, level.Number);
                var current = _level != null && level.Number == _level.Number;
                var c = i % cols;
                var r = i / cols;
                var x0 = 0.05f + (c * 0.3f);
                var y1 = 0.87f - (r * cellH);
                var key = open ? (current ? HookArtKeys.ButtonGreen : HookArtKeys.ButtonBlue) : beaten ? HookArtKeys.ButtonBlue : HookArtKeys.ButtonRed;
                var btn = HookSkin.Button(panel.transform, "Level" + level.Number, key, open ? SurvivalVisuals.PinBuild : beaten ? new Color(0.22f, 0.32f, 0.42f, 1f) : new Color(0.3f, 0.3f, 0.3f, 1f));
                Anchor(btn.GetComponent<RectTransform>(), x0 + 0.01f, y1 - cellH + 0.012f, x0 + 0.29f, y1 - 0.012f);
                var label = level.Number.ToString(CultureInfo.InvariantCulture) + "\n"
                    + (open ? LevelName(level) : beaten ? S("runner.completed", "\u2713 Completed") : S("runner.locked", "Locked"));
                var ink = open ? HookSkin.InkFor(key) : beaten ? new Color(0.62f, 0.9f, 0.62f, 1f) : new Color(0.75f, 0.75f, 0.75f, 1f);
                var t = Fit(HookSkin.Outlined(SurvivalVisuals.Text(btn.transform, "Label", label, 24, TextAnchor.MiddleCenter, ink)), 14, 24);
                Pad(t.rectTransform);
                btn.interactable = open;
                if (open)
                {
                    var n = level.Number;
                    btn.onClick.AddListener(() => PlayLevel(n));
                    btn.gameObject.AddComponent<PressSquash>();
                }
            }

            var close = HookSkin.Button(panel.transform, "Close", HookArtKeys.ButtonRed, new Color(0.65f, 0.18f, 0.15f, 1f));
            Anchor(close.GetComponent<RectTransform>(), 0.3f, 0.02f, 0.7f, 0.1f);
            var closeText = Fit(HookSkin.Outlined(SurvivalVisuals.Text(close.transform, "Label", S("runner.close", "Close"), 32, TextAnchor.MiddleCenter, Color.white)), 18, 32);
            Pad(closeText.rectTransform);
            close.onClick.AddListener(HideLevelList);
        }

        /// <summary>Result-screen gold for stat values (brighter than the resource gold, to read on navy).</summary>
        private static readonly Color ValueGold = new Color(1f, 0.84f, 0.38f, 1f);

        /// <summary>One row of result buttons across the panel; one button alone runs most of the width.</summary>
        private static void ButtonRow(Transform parent, List<(string Name, string Label, string Key, UnityEngine.Events.UnityAction Act)> buttons, float y0, float y1)
        {
            if (buttons.Count == 0)
            {
                return;
            }

            var left = buttons.Count == 1 ? 0.18f : 0.06f;
            var w = (1f - (2f * left)) / buttons.Count;
            for (var i = 0; i < buttons.Count; i++)
            {
                var b = PanelButton(parent, buttons[i].Name, buttons[i].Label, buttons[i].Key, left + (i * w) + 0.015f, left + ((i + 1) * w) - 0.015f, y0, y1);
                b.onClick.AddListener(buttons[i].Act);
            }
        }

        private static Button PanelButton(Transform parent, string name, string label, string key, float x0, float x1, float y0, float y1)
        {
            var btn = HookSkin.Button(parent, name, key, key == HookArtKeys.ButtonGreen ? new Color(0.2f, 0.6f, 0.25f, 1f) : SurvivalVisuals.PinBuild);
            Anchor(btn.GetComponent<RectTransform>(), x0, y0, x1, y1);
            var t = Fit(HookSkin.Outlined(SurvivalVisuals.Text(btn.transform, "Label", label, 38, TextAnchor.MiddleCenter, HookSkin.InkFor(key))), 18, 38);
            t.fontStyle = FontStyle.Bold;
            Pad(t.rectTransform);
            btn.gameObject.AddComponent<PressSquash>();
            return btn;
        }

        private static Text Fit(Text text, int min, int max) => HookSkin.Fit(text, min, max);

        private static void Pad(RectTransform rect) => HookSkin.PadLabel(rect);
    }

    /// <summary>Slow spin for the victory rays.</summary>
    public sealed class RunnerSpin : MonoBehaviour
    {
        private void Update() => transform.Rotate(0f, 0f, -18f * Time.deltaTime);
    }
}
