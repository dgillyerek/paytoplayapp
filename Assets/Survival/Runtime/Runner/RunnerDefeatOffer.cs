#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Survival.Domain.Ids;
using Survival.Domain.Kids;
using Survival.Domain.Store;

namespace Survival.Domain.Runner
{
    public enum RunnerNearMissKind
    {
        None = 0,
        BossFight = 1,
        NearBoss = 2,
        NearFinish = 3
    }

    /// <summary>How close a failed run got to clearing the level (boss fight, near boss arena, or near finish gate).</summary>
    public sealed record RunnerNearMiss(RunnerNearMissKind Kind, int BossHpLeftPct, int MetresToGoal, int ProgressPct)
    {
        public bool IsNearMiss => Kind != RunnerNearMissKind.None;

        public static readonly RunnerNearMiss None = new(RunnerNearMissKind.None, 0, 0, 0);
    }

    /// <summary>Complete defeat-screen offer plan: power shortfall, near-miss framing, and at most one right-sized pack.</summary>
    public sealed record RunnerDefeatPlan(
        double CurrentPower,
        double RequiredPower,
        double PowerRatio,
        int ShortfallPct,
        bool BannerActive,
        double BoostDamagePct,
        double BoostHpPct,
        RunnerNearMiss NearMiss,
        PowerPackRow? Offer,
        bool IsBreakthrough,
        double CountdownSeconds,
        bool ShowSalesTag);

    /// <summary>
    /// Computes power gap vs required power, near-miss framing on close losses (while keeping losses strictly free),
    /// and selects one right-sized power pack (or the 48h one-time L31 Breakthrough Pack when active).
    /// </summary>
    public static class RunnerDefeatOffer
    {
        public const float DefaultNearThreshold = 0.75f;

        public static RunnerNearMiss EvaluateNearMiss(RunnerResult result, float nearThreshold = DefaultNearThreshold)
        {
            if (result.Won)
            {
                return RunnerNearMiss.None;
            }

            if (result.HasBoss)
            {
                if (result.ReachedBoss)
                {
                    var hpLeft = Math.Max(1, Math.Min(100, (int)Math.Ceiling(result.BossHpFraction * 100f)));
                    return new RunnerNearMiss(RunnerNearMissKind.BossFight, hpLeft, 0, 100);
                }

                var bossGoal = result.ArenaLine > 0f ? result.ArenaLine : result.Finish;
                if (bossGoal > 0f && result.Distance / bossGoal >= nearThreshold)
                {
                    var metresLeft = Math.Max(1, (int)Math.Ceiling(bossGoal - result.Distance));
                    var pct = Math.Min(99, (int)Math.Floor(result.Distance / bossGoal * 100f));
                    return new RunnerNearMiss(RunnerNearMissKind.NearBoss, 0, metresLeft, pct);
                }

                return RunnerNearMiss.None;
            }

            var goal = result.Finish;
            if (goal > 0f && result.Distance / goal >= nearThreshold)
            {
                var metresLeft = Math.Max(1, (int)Math.Ceiling(goal - result.Distance));
                var pct = Math.Min(99, (int)Math.Floor(result.Distance / goal * 100f));
                return new RunnerNearMiss(RunnerNearMissKind.NearFinish, 0, metresLeft, pct);
            }

            return RunnerNearMiss.None;
        }

        public static RunnerDefeatPlan Plan(
            RunnerCatalog runner,
            RunnerLevelDef level,
            RunnerResult result,
            RunnerLoadout currentLoadout,
            RunnerRequiredPower? requiredPowers,
            PowerPackShop? shop,
            ChildSafetyPolicy policy,
            bool? bannerActiveOverride = null)
        {
            var currentPower = RunnerBalance.Strength(runner, level, currentLoadout).Power;
            var requiredPower = requiredPowers != null ? requiredPowers.ForLevel(level.Number) : 0;
            var ratio = requiredPower > 0 ? currentPower / requiredPower : 1.0;
            var shortfallPct = requiredPower > 0 && currentPower < requiredPower
                ? Math.Max(1, (int)Math.Round((requiredPower - currentPower) / requiredPower * 100.0))
                : 0;
            var nearMiss = EvaluateNearMiss(result);
            var bannerActive = bannerActiveOverride ?? (shop != null && RunnerBanner.Active(shop.Campaign, RunnerHandoff.PendingBannerSpends));
            var boostDmg = shop != null ? shop.Catalog.BoostDamagePct : 10;
            var boostHp = shop != null ? shop.Catalog.BoostHpPct : 10;

            if (shop == null || !NoPressure.ShowTimedOrPromptedSku(policy))
            {
                return new RunnerDefeatPlan(
                    currentPower,
                    requiredPower,
                    ratio,
                    shortfallPct,
                    bannerActive,
                    boostDmg,
                    boostHp,
                    nearMiss,
                    null,
                    false,
                    0,
                    false);
            }

            var available = shop.Available();
            var (offer, isBreakthrough) = SelectPack(
                currentPower,
                requiredPower,
                bannerActive,
                shop.Catalog.BoostDamageMul,
                shop.Catalog.BoostHpMul,
                available);
            var countdown = isBreakthrough && offer != null && NoPressure.ShowOfferCountdown(policy)
                ? shop.RemainingSeconds(offer.Pack)
                : 0;
            var showTag = offer != null && NoPressure.ShowSalesTag(policy, offer.Offer.Tag);

            return new RunnerDefeatPlan(
                currentPower,
                requiredPower,
                ratio,
                shortfallPct,
                bannerActive,
                boostDmg,
                boostHp,
                nearMiss,
                offer,
                isBreakthrough,
                countdown,
                showTag);
        }

        public static (PowerPackRow? Offer, bool IsBreakthrough) SelectPack(
            double currentPower,
            double requiredPower,
            bool bannerActive,
            double boostDamageMul,
            double boostHpMul,
            IReadOnlyList<PowerPackRow> available)
        {
            if (available.Count == 0)
            {
                return (null, false);
            }

            var byId = new Dictionary<string, PowerPackRow>(StringComparer.Ordinal);
            for (var i = 0; i < available.Count; i++)
            {
                byId[available[i].Offer.Id] = available[i];
            }

            if (byId.TryGetValue(SurvIds.OfferPowerBreakthrough, out var breakthrough))
            {
                return (breakthrough, true);
            }

            var needMul = requiredPower > 0 && currentPower > 0 ? requiredPower / currentPower : 1.0;
            var bannerPowerMul = Math.Max(1.01, boostDamageMul * boostHpMul);
            var effectiveGap = bannerActive ? needMul : needMul / bannerPowerMul;

            string[] preferred;
            if (!bannerActive && needMul <= bannerPowerMul)
            {
                preferred = new[] { SurvIds.OfferPowerT1, SurvIds.OfferPowerT2, SurvIds.OfferPowerT3 };
            }
            else if (!bannerActive && needMul <= bannerPowerMul * 1.12)
            {
                preferred = new[] { SurvIds.OfferPowerT2, SurvIds.OfferPowerT1, SurvIds.OfferPowerT3 };
            }
            else if (effectiveGap <= 1.25)
            {
                preferred = bannerActive
                    ? new[] { SurvIds.OfferPowerStarter, SurvIds.OfferPowerT3, SurvIds.OfferPowerT4 }
                    : new[] { SurvIds.OfferPowerT3, SurvIds.OfferPowerT2, SurvIds.OfferPowerT4 };
            }
            else if (effectiveGap <= 1.55)
            {
                preferred = new[] { SurvIds.OfferPowerT4, SurvIds.OfferPowerT3, SurvIds.OfferPowerT5 };
            }
            else if (effectiveGap <= 2.10)
            {
                preferred = new[] { SurvIds.OfferPowerT5, SurvIds.OfferPowerT4, SurvIds.OfferPowerT6 };
            }
            else
            {
                preferred = new[] { SurvIds.OfferPowerT6, SurvIds.OfferPowerT5, SurvIds.OfferPowerT4 };
            }

            for (var i = 0; i < preferred.Length; i++)
            {
                if (byId.TryGetValue(preferred[i], out var match))
                {
                    return (match, false);
                }
            }

            return (available[0], false);
        }

        public static string FormatCountdown(double seconds)
        {
            var s = Math.Max(0, (long)Math.Ceiling(seconds));
            if (s >= 3600)
            {
                return (s / 3600).ToString(CultureInfo.InvariantCulture) + "h "
                    + ((s % 3600) / 60).ToString("00", CultureInfo.InvariantCulture) + "m";
            }

            if (s >= 60)
            {
                return (s / 60).ToString(CultureInfo.InvariantCulture) + "m "
                    + (s % 60).ToString("00", CultureInfo.InvariantCulture) + "s";
            }

            return s.ToString(CultureInfo.InvariantCulture) + "s";
        }
    }
}
