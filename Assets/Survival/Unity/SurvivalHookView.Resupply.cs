#nullable enable
using System.Collections.Generic;
using System.Globalization;
using Survival.Domain.Base;
using Survival.Domain.Ids;
using Survival.Domain.Theme;
using Survival.Domain.View;
using Survival.Domain.World;
using UnityEngine;
using UnityEngine.UI;

namespace Survival.Unity
{
    /// <summary>
    /// Not enough resources for an upgrade (Derek 2026-12-02): instead of a toast, a sheet shows what is missing, lets the
    /// player open War Chests (won in battles and runner levels) until it is covered, and, out of chests, sells the
    /// missing resources in the Supply Market: exactly the gap, a bundle of every Castle resource, or packs of one
    /// resource, all for gems. Once the upgrade is covered it starts at once. Domain: <see cref="Resupply"/>.
    /// </summary>
    public sealed partial class SurvivalHookView
    {
        /// <summary>Supply Market tab: null = bundles of everything, else one resource id.</summary>
        private string? _resupplyTab;

        private void OpenResupply(string plotId, string? tab = null, bool pop = true)
        {
            if (_hook == null || _hook.Base.Find(plotId) is not { Next: not null } plot)
            {
                return;
            }

            var hook = _hook;
            var resupply = hook.Resupply;
            _resupplyTab = tab;
            var shortfall = resupply.ShortfallFor(plotId);
            var panel = OpenSheet("ResupplySheet", 0.94f, 0.80f, S("resupply.title", "Not Enough Resources"), pop);
            if (panel == null)
            {
                return;
            }

            if (pop)
            {
                Analytics.SurvivalAnalytics.StoreView("resupply", "upgrade_short");
            }

            BalanceBar.Above(panel, hook.Wallet, BalanceBarIds.Building);

            // ---- what the upgrade still needs ----
            var art = HookSkin.Art(panel, "Building", BuildingVisual.For(plot, Tiers).ArtKey, SurvivalVisuals.PinBuild);
            HookSkin.Box(art.rectTransform, 0.04f, 0.79f, 0.20f, 0.90f);
            var head = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Head",
                PlotName(plotId) + "  ·  " + string.Format(CultureInfo.InvariantCulture, S("resupply.needs", "Lv {0} still needs"), plot.Next.Level),
                24, TextAnchor.MiddleLeft, HookSkin.Cream), 1.8f);
            head.fontStyle = FontStyle.Bold;
            HookSkin.Fit(head, 13, 24);
            HookSkin.Box(head.rectTransform, 0.22f, 0.855f, 0.96f, 0.90f);
            if (shortfall.Count == 0)
            {
                var ready = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Ready", S("resupply.ready", "You have everything!"), 22, TextAnchor.MiddleLeft, FreeGreen), 1.5f);
                HookSkin.Box(ready.rectTransform, 0.22f, 0.795f, 0.96f, 0.85f);
            }
            else
            {
                var x = 0.22f;
                var w = Mathf.Min(0.25f, 0.74f / shortfall.Count);
                foreach (var pair in shortfall)
                {
                    var icon = HookSkin.ResIcon(panel, "Need_" + pair.Key, pair.Key, ResColor(pair.Key), ResGlyph(pair.Key));
                    HookSkin.Box(icon.rectTransform, x, 0.797f, x + 0.055f, 0.85f);
                    var amt = HookSkin.Outlined(SurvivalVisuals.Text(panel, "NeedAmt_" + pair.Key, "-" + ChipWallet.FormatCompact(pair.Value), 22, TextAnchor.MiddleLeft, Warn), 1.5f);
                    amt.fontStyle = FontStyle.Bold;
                    HookSkin.Fit(amt, 12, 22);
                    HookSkin.Box(amt.rectTransform, x + 0.06f, 0.797f, x + w, 0.85f);
                    x += w;
                }
            }

            // ---- War Chests ----
            var chestRow = HookSkin.Panel(panel, "Chests", HookArtKeys.Chip, SurvivalVisuals.RowFill, 0.6f);
            HookSkin.Box(chestRow.rectTransform, 0.04f, 0.64f, 0.96f, 0.775f);
            var chestIcon = HookSkin.Art(chestRow.transform, "Chest", resupply.ChestCount > 0 ? HookArtKeys.ChestClosed : HookArtKeys.ChestOpen, SurvivalVisuals.Reward);
            chestIcon.preserveAspect = true;
            HookSkin.Box(chestIcon.rectTransform, 0.02f, 0.08f, 0.17f, 0.92f);
            if (resupply.ChestCount <= 0)
            {
                chestIcon.color = new Color(0.6f, 0.6f, 0.65f, 1f);
            }

            var chestHead = HookSkin.Outlined(SurvivalVisuals.Text(chestRow.transform, "Head",
                string.Format(CultureInfo.InvariantCulture, S("resupply.chests.head", "War Chests  x{0}"), resupply.ChestCount), 24, TextAnchor.MiddleLeft, SurvivalVisuals.Reward), 1.5f);
            chestHead.fontStyle = FontStyle.Bold;
            HookSkin.Box(chestHead.rectTransform, 0.19f, 0.52f, 0.68f, 0.95f);
            var chestBody = HookSkin.Outlined(SurvivalVisuals.Text(chestRow.transform, "Body",
                resupply.ChestCount > 0
                    ? S("resupply.chests.body", "Random resources won in battles and runner levels.")
                    : S("resupply.chests.none", "Win battles and runner levels to earn War Chests."),
                16, TextAnchor.UpperLeft, SurvivalVisuals.Cream), 1.2f);
            HookSkin.Fit(chestBody, 11, 16);
            HookSkin.Box(chestBody.rectTransform, 0.19f, 0.06f, 0.68f, 0.52f);
            var canOpen = resupply.ChestCount > 0 && shortfall.Count > 0;
            var openText = SheetButton(chestRow.rectTransform, "Open", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.70f, 0.18f, 0.98f, 0.82f, 24, out var openBtn);
            openText.text = S("resupply.chests.open", "OPEN");
            HookSkin.SetButton(openBtn.GetComponent<Image>(), HookArtKeys.ButtonGold, canOpen ? SurvivalVisuals.MineFill : Disabled, canOpen, 0.5f);
            if (canOpen)
            {
                Ornaments.Shine(openBtn.GetComponent<RectTransform>());
            }

            var openRt = openBtn.GetComponent<RectTransform>();
            Wire(openBtn, () => OpenChestsFor(plotId, openRt));

            // ---- Supply Market ----
            var market = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Market", S("resupply.market", "Supply Market"), 26, TextAnchor.MiddleCenter, SurvivalVisuals.Reward), 1.8f);
            market.fontStyle = FontStyle.Bold;
            HookSkin.Box(market.rectTransform, 0.04f, 0.585f, 0.96f, 0.632f);

            var y = 0.58f;
            if (resupply.GapOffer(shortfall) is { } gap)
            {
                OfferRow(panel, plotId, gap, S("resupply.gap", "Fill the gap"), y - 0.085f, y, true);
                y -= 0.095f;
            }

            // Tabs: All (bundles) then one per resource.
            var tabs = new List<string?> { null };
            tabs.AddRange(Resupply.MarketResources);
            var tw = 0.92f / tabs.Count;
            for (var i = 0; i < tabs.Count; i++)
            {
                var id = tabs[i];
                var on = id == tab;
                var key = on ? HookArtKeys.ButtonBlue : HookArtKeys.Chip;
                var label = SheetButton(panel, "Tab_" + (id ?? "all"), key, on ? SurvivalVisuals.PinBuild : SurvivalVisuals.PanelSoft, 0.04f + (i * tw) + 0.004f, y - 0.05f, 0.04f + ((i + 1) * tw) - 0.004f, y, 18, out var tabBtn);
                label.text = id == null ? S("resupply.tab.all", "All") : ResName(id);
                label.color = on ? HookSkin.Cream : SurvivalVisuals.Cream;
                HookSkin.Fit(label, 11, 18);
                Wire(tabBtn, () =>
                {
                    if (_resupplyTab != id)
                    {
                        OpenResupply(plotId, id, pop: false);
                    }
                });
            }

            y -= 0.06f;
            var offers = tab == null ? resupply.Bundles() : resupply.Packs(tab);
            var rowH = Mathf.Min(0.085f, (y - 0.12f) / Mathf.Max(1, offers.Count));
            foreach (var offer in offers)
            {
                var title = offer.Kind == SupplyOfferKinds.Bundle
                    ? S("resupply.bundle." + offer.Tier, offer.Tier == 0 ? "Builder's Crate" : "Castle Stockpile")
                    : S("resupply.pack." + offer.Tier, offer.Tier switch { 0 => "Handful", 1 => "Wagon", _ => "Warehouse" });
                OfferRow(panel, plotId, offer, title, y - rowH + 0.006f, y, false);
                y -= rowH;
            }

            var closeText = SheetButton(panel, "Close", HookArtKeys.ButtonRed, SurvivalVisuals.PanelSoft, 0.33f, 0.025f, 0.67f, 0.095f, 20, out var close);
            closeText.text = S("hook.close", "Close");
            Wire(close, CloseSheet);
        }

        /// <summary>One Supply Market row: title, what it grants, a SAVE tag, and the gem price button.</summary>
        private void OfferRow(RectTransform panel, string plotId, SupplyOffer offer, string title, float y0, float y1, bool highlight)
        {
            var row = HookSkin.Panel(panel, "Offer_" + offer.Id, HookArtKeys.Chip, highlight ? new Color(0.16f, 0.13f, 0.06f, 0.96f) : SurvivalVisuals.RowFill, 0.6f);
            HookSkin.Box(row.rectTransform, 0.04f, y0, 0.96f, y1);
            var t = HookSkin.Outlined(SurvivalVisuals.Text(row.transform, "Title", title, 20, TextAnchor.MiddleLeft, highlight ? SurvivalVisuals.Reward : HookSkin.Cream), 1.4f);
            t.fontStyle = FontStyle.Bold;
            HookSkin.Fit(t, 11, 20);
            HookSkin.Box(t.rectTransform, 0.03f, 0.52f, 0.44f, 0.96f);
            if (offer.SavePercent > 0)
            {
                var tag = SurvivalVisuals.Image(row.transform, "Save", new Color(0.85f, 0.25f, 0.30f, 1f));
                HookSkin.TrySkin(tag, HookArtKeys.RibbonRed, 0.4f);
                HookSkin.Box(tag.rectTransform, 0.45f, 0.56f, 0.66f, 0.96f);
                var st = HookSkin.Outlined(SurvivalVisuals.Text(tag.transform, "T", string.Format(CultureInfo.InvariantCulture, S("resupply.save", "SAVE {0}%"), offer.SavePercent), 15, TextAnchor.MiddleCenter, Color.white), 1.2f);
                st.fontStyle = FontStyle.Bold;
                SurvivalVisuals.Stretch(st.rectTransform);
            }

            // What it grants: icon + amount for each resource.
            var x = 0.03f;
            var w = Mathf.Min(0.22f, 0.66f / Mathf.Max(1, offer.Grants.Count));
            foreach (var pair in offer.Grants)
            {
                var icon = HookSkin.ResIcon(row.transform, "Icon_" + pair.Key, pair.Key, ResColor(pair.Key), ResGlyph(pair.Key));
                HookSkin.Box(icon.rectTransform, x, 0.05f, x + 0.05f, 0.52f);
                var amt = HookSkin.Outlined(SurvivalVisuals.Text(row.transform, "Amt_" + pair.Key, "+" + ChipWallet.FormatCompact(pair.Value), 18, TextAnchor.MiddleLeft, ResColor(pair.Key)), 1.2f);
                amt.fontStyle = FontStyle.Bold;
                HookSkin.Fit(amt, 10, 18);
                HookSkin.Box(amt.rectTransform, x + 0.055f, 0.05f, x + w, 0.52f);
                x += w;
            }

            var affordable = _hook != null && _hook.Resupply.GemShortfall(offer) == 0;
            var key = highlight ? HookArtKeys.ButtonGold : HookArtKeys.ButtonGreen;
            var priceText = SheetButton(row.rectTransform, "Buy", key, highlight ? SurvivalVisuals.MineFill : FreeGreen, 0.70f, 0.12f, 0.98f, 0.88f, 22, out var buy);
            priceText.text = "      " + ChipWallet.FormatGrouped(offer.Gems);
            HookSkin.Fit(priceText, 12, 22);
            if (!affordable)
            {
                priceText.color = Warn;
            }

            var gem = HookSkin.ResIcon(buy.transform, "Gem", SurvIds.ResHard, ResColor(SurvIds.ResHard), ResGlyph(SurvIds.ResHard));
            HookSkin.Box(gem.rectTransform, 0.08f, 0.15f, 0.32f, 0.85f);
            var buyRt = buy.GetComponent<RectTransform>();
            Wire(buy, () => BuySupplies(plotId, offer, title, buyRt));
        }

        /// <summary>Open War Chests until the upgrade is covered (or none are left); one celebration for all of them.</summary>
        private void OpenChestsFor(string plotId, RectTransform button)
        {
            if (_hook == null || _hook.Base.Find(plotId) is not { Next: not null } plot)
            {
                return;
            }

            var resupply = _hook.Resupply;
            if (resupply.ChestCount <= 0 || resupply.ShortfallFor(plotId).Count == 0)
            {
                SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiDeny);
                StartCoroutine(Shake(button));
                return;
            }

            var held = new Dictionary<string, int>(System.StringComparer.Ordinal);
            foreach (var res in Resupply.MarketResources)
            {
                held[res] = 0;
            }

            Hold(held);
            var opened = resupply.OpenFor(plot.UpgradeCost);
            var total = new Dictionary<string, int>(System.StringComparer.Ordinal);
            foreach (var chest in opened)
            {
                foreach (var pair in chest)
                {
                    total.TryGetValue(pair.Key, out var have);
                    total[pair.Key] = have + pair.Value;
                }
            }

            foreach (var res in Resupply.MarketResources)
            {
                if (!total.ContainsKey(res))
                {
                    Release(res);
                }
            }

            Analytics.SurvivalAnalytics.OfferTapped("resupply.war_chest", "resupply");
            SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiGift);
            var title = opened.Count == 1
                ? S("resupply.chests.opened_one", "War Chest opened")
                : string.Format(CultureInfo.InvariantCulture, S("resupply.chests.opened", "War Chests opened x{0}"), opened.Count);
            AfterResupply(plotId, title, total, NormCenterOf(button));
        }

        /// <summary>Buy a Supply Market offer for gems; short on gems opens the Gem Shop for the difference.</summary>
        private void BuySupplies(string plotId, SupplyOffer offer, string title, RectTransform button)
        {
            if (_hook == null)
            {
                return;
            }

            var resupply = _hook.Resupply;
            Analytics.SurvivalAnalytics.OfferTapped(offer.Id, "resupply");
            var need = resupply.GemShortfall(offer);
            if (need > 0)
            {
                Analytics.SurvivalAnalytics.GemShortfall("resupply", offer.Id, offer.Gems, _hook.Wallet.Get(SurvIds.ResHard));
                SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiDeny);
                StartCoroutine(Shake(button));
                Toast(NormCenterOf(button), S("campaign.need_gems", "Not enough gems"), Warn);
                OpenShop("resupply_shortfall", need);
                return;
            }

            Hold(offer.Grants);
            if (!resupply.TryBuy(offer))
            {
                Release(offer.Grants);
                SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiDeny);
                StartCoroutine(Shake(button));
                return;
            }

            SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiPurchaseSuccess);
            AfterResupply(plotId, title, offer.Grants, NormCenterOf(button));
        }

        /// <summary>
        /// Covered: the reward celebration plays, the sheet closes and the upgrade starts. Still short: the sheet redraws on
        /// the same tab and the gains float up over it (and fly to the HUD chips). A celebration would sit under the redrawn
        /// sheet, so it is kept for the covered case.
        /// </summary>
        private void AfterResupply(string plotId, string title, IReadOnlyDictionary<string, int> gains, Vector2 at)
        {
            if (_hook != null && _hook.Base.CheckUpgrade(plotId) == UpgradeBlock.None)
            {
                QueueCelebration(title, gains);
                RefreshAll();
                CloseSheet();
                OnPlotAction(plotId);
                return;
            }

            Release(gains);
            RefreshAll();
            OpenResupply(plotId, _resupplyTab, pop: false);
            ShowGains(at, title, gains);
        }

        /// <summary>Title then one "+N Resource" line per gain, rising from <paramref name="at"/>; coins fly to each chip.</summary>
        private void ShowGains(Vector2 at, string title, IReadOnlyDictionary<string, int> gains)
        {
            var y = at.y + 0.02f + (gains.Count * 0.034f);
            FloatText(new Vector2(0.5f, y), title, SurvivalVisuals.Reward, 30);
            foreach (var pair in gains)
            {
                y -= 0.034f;
                FloatText(new Vector2(0.5f, y), "+" + ChipWallet.FormatGrouped(pair.Value) + " " + ResName(pair.Key), ResColor(pair.Key), 30);
                StartCoroutine(FlyReward(pair.Key, new Vector2(0.5f, y), 6));
            }

            StartCoroutine(SparkBurst(at, SurvivalVisuals.Reward, 14, 0.07f));
        }
    }
}
