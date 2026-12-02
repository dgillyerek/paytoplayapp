#nullable enable
using Survival.Domain.Base;
using Survival.Domain.Clock;
using Survival.Domain.Ids;
using Survival.Domain.Theme;
using Survival.Domain.View;
using UnityEngine;
using Survival.Unity.Kids;
using UnityEngine.UI;

namespace Survival.Unity
{
    /// <summary>
    /// The temporary builder (Derek 2026-10-30): tapping Upgrade / Build while every builder is busy opens a sheet
    /// offering one more builder for 12 hours ($1.99, sandbox). Buying starts the job that asked for it at once.
    /// While hired, the sheet's timer and the building sheet's upgrade line show how long it stays.
    /// </summary>
    public sealed partial class SurvivalHookView
    {
        /// <summary>Open the offer for <paramref name="plotId"/>'s upgrade, or for placing <paramref name="buildType"/>.</summary>
        private void OpenTempBuilder(string? plotId, string? buildType = null, string? spotId = null)
        {
            if (_hook == null)
            {
                return;
            }

            var hook = _hook;
            var offerPermanent = hook.PermanentBuilderOffered;
            var offerTemp = !hook.Timers.ExtraSlotActive && hook.TempBuilderProduct != null;
            var panel = OpenSheet("TempBuilderSheet", 0.86f, offerPermanent && offerTemp ? 0.62f : 0.52f, S("builder.temp.title", "All Builders Busy"));
            if (panel == null)
            {
                return;
            }

            BalanceBar.Above(panel, hook.Wallet, BalanceBarIds.Building);
            var art = HookSkin.Art(panel, "Building", plotId != null && hook.Base.Find(plotId) is { } p ? BuildingVisual.For(p, Tiers).ArtKey : HookArtKeys.ForPlot(plotId ?? ""), SurvivalVisuals.PinBuild);
            HookSkin.Box(art.rectTransform, 0.05f, 0.68f, 0.28f, 0.89f);
            var headText = offerPermanent
                ? S("builder.perm.head", "Unlock a Second Builder")
                : S("builder.temp.head", "Hire an extra builder");
            var bodyText = offerPermanent
                ? S("builder.perm.body", "Permanently build two things at once, forever — or hire a temporary builder for 12 hours.")
                : S("builder.temp.body", "One more builder works for you for 12 hours. This job starts right away.");
            var head = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Head", headText, 26, TextAnchor.MiddleLeft, HookSkin.Cream), 2f);
            head.fontStyle = FontStyle.Bold;
            HookSkin.Fit(head, 14, 26);
            HookSkin.Box(head.rectTransform, 0.31f, 0.80f, 0.95f, 0.88f);
            var body = HookSkin.Outlined(SurvivalVisuals.Text(panel, "Body", bodyText, 18, TextAnchor.UpperLeft, SurvivalVisuals.Cream), 1.4f);
            HookSkin.Fit(body, 11, 18);
            HookSkin.Box(body.rectTransform, 0.31f, 0.67f, 0.95f, 0.80f);

            var showSku = Survival.Domain.Kids.NoPressure.ShowTimedOrPromptedSku(KidSafety.Policy);
            var btnTop = 0.65f;
            if (showSku)
            {
                Analytics.SurvivalAnalytics.StoreView("temp_builder", plotId != null ? "upgrade_busy" : "build_busy");
                if (offerPermanent)
                {
                    Analytics.SurvivalAnalytics.OfferShown("offer.permanent_builder", "temp_builder", SurvIds.SkuPermanentBuilder);
                }

                if (offerTemp)
                {
                    Analytics.SurvivalAnalytics.OfferShown("offer.temp_builder", "temp_builder", SurvIds.SkuTempBuilder);
                }
            }

            if (offerPermanent && showSku)
            {
                var permPrice = hook.Store.DisplayPrice(SurvIds.SkuPermanentBuilder);
                if (permPrice.Length == 0)
                {
                    permPrice = hook.PermanentBuilderProduct?.PriceLabel ?? "$4.99";
                }

                var permText = SheetButton(panel, "BuyPermanent", HookArtKeys.ButtonGold, SurvivalVisuals.MineFill, 0.08f, btnTop - 0.11f, 0.92f, btnTop, 25, out var permBtn);
                permText.text = Fmt("builder.perm.buy", "Second Builder (Forever)  \u00b7  {0}", permPrice);
                permText.color = HookSkin.Cream;
                HookSkin.Fit(permText, 13, 25);
                Ornaments.Shine(permBtn.GetComponent<RectTransform>());
                var permRt = permBtn.GetComponent<RectTransform>();
                Wire(permBtn, () =>
                {
                    Analytics.SurvivalAnalytics.OfferTapped("offer.permanent_builder", "temp_builder", SurvIds.SkuPermanentBuilder);
                    Analytics.SurvivalAnalytics.IapAttempt(SurvIds.SkuPermanentBuilder, "offer.permanent_builder", "temp_builder");
                    void Done(bool ok)
                    {
                        if (!ok)
                        {
                            Analytics.SurvivalAnalytics.IapFail(SurvIds.SkuPermanentBuilder, "cancelled_or_failed", "offer.permanent_builder", "temp_builder");
                            SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiDeny);
                            Toast(NormCenterOf(permRt), S("builder.temp.failed", "Purchase cancelled"), Warn);
                            return;
                        }

                        Analytics.SurvivalAnalytics.IapSuccess(SurvIds.SkuPermanentBuilder, "offer.permanent_builder", "temp_builder");
                        SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UpgradeStart);
                        SaveVillage();
                        CloseSheet();
                        Toast(new Vector2(0.5f, 0.55f), S("builder.perm.unlocked", "Second Builder unlocked forever!"), SurvivalVisuals.PinBuild);
                        RefreshAll();
                    }

                    if (plotId != null)
                    {
                        hook.BuyPermanentBuilderAndUpgrade(plotId, Done);
                    }
                    else if (buildType != null)
                    {
                        hook.BuyPermanentBuilderAndBuild(buildType, spotId, plot => Done(plot != null));
                    }
                    else
                    {
                        hook.BuyPermanentBuilder(o => Done(o.Ok));
                    }
                });
                btnTop -= 0.125f;
            }

            if (offerTemp && showSku)
            {
                var price = hook.Store.DisplayPrice(SurvIds.SkuTempBuilder);
                if (price.Length == 0)
                {
                    price = hook.TempBuilderProduct?.PriceLabel ?? "$1.99";
                }

                var key = offerPermanent ? HookArtKeys.ButtonBlue : HookArtKeys.ButtonGold;
                var buyText = SheetButton(panel, "Buy", key, SurvivalVisuals.MineFill, 0.12f, btnTop - 0.095f, 0.88f, btnTop, 23, out var buy);
                buyText.text = Fmt("builder.temp.buy", "Hire for 12h  \u00b7  {0}", price);
                buyText.color = HookSkin.Cream;
                HookSkin.Fit(buyText, 13, 23);
                var buyRt = buy.GetComponent<RectTransform>();
                Wire(buy, () =>
                {
                    Analytics.SurvivalAnalytics.OfferTapped("offer.temp_builder", "temp_builder", SurvIds.SkuTempBuilder);
                    Analytics.SurvivalAnalytics.IapAttempt(SurvIds.SkuTempBuilder, "offer.temp_builder", "temp_builder");
                    void Done(bool ok)
                    {
                        if (!ok)
                        {
                            Analytics.SurvivalAnalytics.IapFail(SurvIds.SkuTempBuilder, "cancelled_or_failed", "offer.temp_builder", "temp_builder");
                            SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UiDeny);
                            Toast(NormCenterOf(buyRt), S("builder.temp.failed", "Purchase cancelled"), Warn);
                            return;
                        }

                        Analytics.SurvivalAnalytics.IapSuccess(SurvIds.SkuTempBuilder, "offer.temp_builder", "temp_builder");
                        SurvivalAudio.Play(Survival.Domain.Audio.AudioCues.UpgradeStart);
                        SaveVillage();
                        CloseSheet();
                        Toast(new Vector2(0.5f, 0.55f), S("builder.temp.hired", "Extra builder hired for 12h!"), SurvivalVisuals.PinBuild);
                        RefreshAll();
                    }

                    if (plotId != null)
                    {
                        hook.HireTempBuilderAndUpgrade(plotId, Done);
                    }
                    else if (buildType != null)
                    {
                        hook.HireTempBuilderAndBuild(buildType, spotId, plot => Done(plot != null));
                    }
                });
                btnTop -= 0.11f;
            }

            if (showSku)
            {
                ShowSandboxBanner(panel, 0f, btnTop - 0.04f, 1f, btnTop, 14);
                btnTop -= 0.045f;
            }

            var closeText = SheetButton(panel, "Close", HookArtKeys.ButtonRed, SurvivalVisuals.PanelSoft, 0.33f, 0.025f, 0.67f, 0.105f, 20, out var close);
            closeText.text = S("hook.close", "Close");
            var busyHead = HookSkin.Outlined(SurvivalVisuals.Text(panel, "BusyHead", S("builder.busy.head", "Your builders are working on \u00b7 tap to speed up"), 16, TextAnchor.MiddleCenter, SurvivalVisuals.Cream), 1.2f);
            HookSkin.Box(busyHead.rectTransform, 0.05f, btnTop - 0.045f, 0.95f, btnTop);
            var busyTick = BusyBuilderStrip(panel, 0.06f, 0.12f, 0.94f, btnTop - 0.045f);
            _sheetRefresh = busyTick;
            busyTick();

            Wire(close, CloseSheet);
        }

        /// <summary>"Extra builder 11:42:05" while the temporary builder is hired, else empty.</summary>
        private string TempBuilderLine()
        {
            if (_hook == null || !_hook.Timers.ExtraSlotActive)
            {
                return "";
            }

            return Fmt("builder.temp.left", "Extra builder  {0}", TimerQueue.FormatClock(_hook.Timers.ExtraSlotRemaining));
        }
    }
}
