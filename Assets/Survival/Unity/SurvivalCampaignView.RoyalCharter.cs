#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Survival.Domain.Ids;
using Survival.Domain.Store;
using Survival.Domain.Subscription;
using Survival.Domain.Theme;
using Survival.Domain.View;
using Survival.Unity.Kids;
using UnityEngine;
using UnityEngine.UI;

namespace Survival.Unity
{
    /// <summary>
    /// Royal Charter monthly subscription: a rail button (slot 5) with a red "1" badge when today's daily gems are
    /// ready. Grants 50 gems every day, the second builder while subscribed, and farms that collect themselves.
    /// Saved in royal_charter.json next to daily_login.json and crusade_banner.json.
    /// </summary>
    public sealed partial class SurvivalCampaignView
    {
        public const string RoyalCharterSheetName = "RoyalCharterSheet";
        public const string RoyalCharterRailName = "RoyalCharter";
        private const int RoyalCharterRailSlot = 5;

        private RoyalCharter? _royalCharter;
        private StoreSystem? _charterStore;
        private Image? _charterBadge;
        private Text? _charterBadgeCount;

        /// <summary>The monthly Royal Charter subscription (null until the Play HUD is up).</summary>
        public RoyalCharter? Charter => _royalCharter;

        public static string RoyalCharterPath => Path.Combine(Application.persistentDataPath, RoyalCharter.FileName);

        partial void EngageAttach_RoyalCharter()
        {
            var campaign = Campaign!;
            _royalCharter = new RoyalCharter(campaign.Clock, TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalSeconds);
            try
            {
                if (File.Exists(RoyalCharterPath) && !_royalCharter.Load(File.ReadAllText(RoyalCharterPath)))
                {
                    Debug.LogWarning("Royal Charter: save unreadable, starting fresh. " + RoyalCharterPath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            var hook = _session?.Hook;
            if (hook != null)
            {
                _charterStore = RoyalCharter.MakeStore(hook.Store.ProductFor(RoyalCharter.Sku), hook.Store.Purchases, campaign.Wallet);
                hook.SyncRoyalCharter(_royalCharter);
            }

            _royalCharter.Changed += OnCharterChanged;
            ApplyLiveEntitlements();
            RailButton(RoyalCharterRailSlot, RoyalCharterRailName, "\u265B", S("charter.rail", "CHARTER"), new Color(0.52f, 0.24f, 0.62f, 1f), OpenRoyalCharter, out var badge, out var count, HookArtKeys.HeroTome);
            _charterBadge = badge;
            _charterBadgeCount = count;
            SaveRoyalCharter();
        }

        partial void EngageTick_RoyalCharter()
        {
            var c = _royalCharter;
            if (c == null)
            {
                return;
            }

            _session?.Hook?.SyncRoyalCharter(c);
            RailBadge(_charterBadge, _charterBadgeCount, c.CanClaimDaily ? 1 : 0);
            RailShown(RoyalCharterRailName, RailActionable.RoyalCharter(c));
        }

        private void OnCharterChanged()
        {
            _session?.Hook?.SyncRoyalCharter(_royalCharter);
            SaveRoyalCharter();
        }

        private void SaveRoyalCharter()
        {
            if (_royalCharter == null)
            {
                return;
            }

            try
            {
                File.WriteAllText(RoyalCharterPath, _royalCharter.Save());
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        public void OpenRoyalCharter()
        {
            if (_royalCharter == null || _overlay == null || Campaign == null)
            {
                return;
            }

            var c = _royalCharter;
            var panel = OpenSheet(RoyalCharterSheetName, S("charter.title", "Royal Charter"), 0.78f);

            var head = HookSkin.Panel(panel, "CharterHead", HookArtKeys.Plate, new Color(0.28f, 0.12f, 0.42f, 1f), 0.7f);
            head.raycastTarget = false;
            HookSkin.Box(head.rectTransform, 0.04f, 0.76f, 0.96f, 0.90f);
            Ornaments.Bevel(head.transform, 0.6f);
            Ornaments.Frame(head.transform, Ornaments.Gold, 2f);
            var crown = HookSkin.Outlined(SurvivalVisuals.Text(head.transform, "Crown", "\u265B", 54, TextAnchor.MiddleCenter, SurvivalVisuals.Reward), 2f);
            crown.raycastTarget = false;
            HookSkin.Box(crown.rectTransform, 0.02f, 0.05f, 0.18f, 0.95f);
            var status = HookSkin.Outlined(SurvivalVisuals.Text(head.transform, "Status", "", 24, TextAnchor.MiddleLeft, SurvivalVisuals.Reward), 1.5f);
            status.fontStyle = FontStyle.Bold;
            status.raycastTarget = false;
            HookSkin.Fit(status, 13, 24);
            HookSkin.Box(status.rectTransform, 0.20f, 0.50f, 0.96f, 0.92f);
            var sub = HookSkin.Outlined(SurvivalVisuals.Text(head.transform, "Sub", S("charter.sub", "Monthly royal membership: daily gems, a second builder, and self-collecting farms."), 16, TextAnchor.MiddleLeft, SurvivalVisuals.Cream), 1.1f);
            sub.raycastTarget = false;
            HookSkin.Fit(sub, 10, 16);
            HookSkin.Box(sub.rectTransform, 0.20f, 0.06f, 0.96f, 0.50f);

            ShowSandboxBanner(panel, 0f, 0.732f, 1f, 0.758f, 14);
            BalanceBar.Inside(panel, Campaign.Wallet, new[] { SurvIds.ResHard, SurvIds.ResFood, SurvIds.ResSoft }, 0.06f, 0.675f, 0.94f, 0.728f);

            CharterPerkCard(panel, "PerkGems", 0.535f, 0.660f, "\u25C6",
                Fmt("charter.perk.gems_title", "{0} Gems Every Day", RoyalCharter.DailyGems),
                S("charter.perk.gems_body", "Claim a fresh stipend of gems every calendar day while subscribed."));
            CharterPerkCard(panel, "PerkBuilder", 0.395f, 0.520f, "\u2692",
                S("charter.perk.builder_title", "Second Builder Included"),
                S("charter.perk.builder_body", "Upgrade and build two things at once while your Charter is active."));
            CharterPerkCard(panel, "PerkFarms", 0.255f, 0.380f, "\u2618",
                S("charter.perk.farms_title", "Self-Collecting Farms"),
                S("charter.perk.farms_body", "Farms harvest food into your stores automatically — never cap out."));

            var actionLabel = SheetButton(panel, "Action", HookArtKeys.ButtonGold, Ornaments.Gold, 0.08f, 0.125f, 0.92f, 0.225f, 26, out var actionBtn);
            var actionImg = actionBtn.GetComponent<Image>();
            Ornaments.Shine(actionBtn.GetComponent<RectTransform>());
            Wire(actionBtn, () =>
            {
                if (c.IsActive)
                {
                    if (!c.CanClaimDaily)
                    {
                        return;
                    }

                    var got = c.ClaimDaily(Campaign.Wallet);
                    if (got != null)
                    {
                        OpenRoyalCharter();
                        Celebrate(S("charter.claimed", "Royal Charter gems claimed!"), new Dictionary<string, int>(got));
                    }

                    return;
                }

                BuyRoyalCharter();
            });

            var closeLabel = SheetButton(panel, "Close", HookArtKeys.ButtonRed, SurvivalVisuals.PanelSoft, 0.30f, 0.025f, 0.70f, 0.10f, 22, out var closeBtn);
            closeLabel.text = S("hook.close", "Close");
            Wire(closeBtn, CloseSheet);

            void Refresh()
            {
                if (c.IsActive)
                {
                    status.text = Fmt("charter.active_days", "ACTIVE \u00b7 {0} days left", c.DaysLeft);
                    actionBtn.gameObject.SetActive(true);
                    var canClaim = c.CanClaimDaily;
                    actionBtn.interactable = canClaim;
                    var key = canClaim ? HookArtKeys.ButtonGreen : HookArtKeys.ButtonBlue;
                    HookSkin.SetButton(actionImg, key, canClaim ? FreeGreen : Disabled, canClaim);
                    actionLabel.text = canClaim
                        ? Fmt("charter.claim_daily", "CLAIM {0} GEMS", RoyalCharter.DailyGems)
                        : Fmt("charter.next_in", "Next gems in {0}", RailTime(c.SecondsUntilNextClaim));
                }
                else
                {
                    status.text = S("charter.inactive", "ROYAL CHARTER \u00b7 MONTHLY");
                    var canBuy = Survival.Domain.Kids.NoPressure.ShowTimedOrPromptedSku(KidSafety.Policy);
                    actionBtn.gameObject.SetActive(canBuy);
                    actionBtn.interactable = canBuy;
                    HookSkin.SetButton(actionImg, HookArtKeys.ButtonGold, Ornaments.Gold, canBuy);
                    var price = _charterStore?.ProductFor(RoyalCharter.Sku)?.PriceLabel ?? RoyalCharter.FallbackPrice;
                    actionLabel.text = Fmt("charter.subscribe", "SUBSCRIBE  \u00b7  {0}", price);
                }

                FitButtonLabel(actionLabel, 26);
            }

            Refresh();
            _sheetRefresh = Refresh;
        }

        private static void CharterPerkCard(RectTransform panel, string name, float y0, float y1, string glyph, string title, string body)
        {
            var card = HookSkin.Panel(panel, name, HookArtKeys.Plate, new Color(0.14f, 0.18f, 0.34f, 1f), 0.55f);
            card.raycastTarget = false;
            HookSkin.Box(card.rectTransform, 0.04f, y0, 0.96f, y1);
            Ornaments.Bevel(card.transform, 0.5f);
            Ornaments.Frame(card.transform, Ornaments.Gold, 1.5f);
            var g = HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "Glyph", glyph, 38, TextAnchor.MiddleCenter, SurvivalVisuals.Reward), 1.8f);
            g.raycastTarget = false;
            HookSkin.Box(g.rectTransform, 0.02f, 0.08f, 0.16f, 0.92f);
            var t = HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "Title", title, 21, TextAnchor.MiddleLeft, SurvivalVisuals.Reward), 1.4f);
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            HookSkin.Fit(t, 12, 21);
            HookSkin.Box(t.rectTransform, 0.18f, 0.52f, 0.96f, 0.92f);
            var b = HookSkin.Outlined(SurvivalVisuals.Text(card.transform, "Body", body, 15, TextAnchor.UpperLeft, SurvivalVisuals.Cream), 1.1f);
            b.raycastTarget = false;
            HookSkin.Fit(b, 10, 15);
            HookSkin.Box(b.rectTransform, 0.18f, 0.08f, 0.96f, 0.52f);
        }

        private void BuyRoyalCharter()
        {
            var c = _royalCharter;
            if (c == null || _charterStore == null)
            {
                _hook?.Say(_overlay!, S("store.power_packs.failed", "Purchase failed"), Warn);
                return;
            }

            _charterStore.BuySku(RoyalCharter.OfferId, outcome =>
            {
                if (outcome.Ok)
                {
                    c.Activate(outcome.ExpiresAt);
                    _session?.Hook?.SyncRoyalCharter(c);
                    var firstDay = c.ClaimDaily(Campaign!.Wallet);
                    OpenRoyalCharter();
                    Celebrate(S("charter.subscribed", "Royal Charter active!"), firstDay != null ? new Dictionary<string, int>(firstDay) : new Dictionary<string, int>());
                }
                else
                {
                    _hook?.Say(_overlay!, S("store.power_packs.failed", "Purchase failed"), Warn);
                }
            });
        }
    }
}
