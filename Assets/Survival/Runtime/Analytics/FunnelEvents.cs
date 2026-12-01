#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Survival.Domain.Analytics
{
    /// <summary>
    /// Soft-launch core funnel. Names are stable; props are allow-listed per event so a future vendor sink cannot
    /// accidentally ship ad IDs, device IDs, or free-text PII. Age gate only ever carries the band string.
    /// </summary>
    public static class FunnelEvents
    {
        public const string FirstOpen = "first_open";
        public const string AgeGateShown = "age_gate_shown";
        public const string AgeGateCompleted = "age_gate_completed";
        public const string TutorialStepStart = "tutorial_step_start";
        public const string TutorialStepComplete = "tutorial_step_complete";
        public const string QuestStepComplete = "quest_step_complete";
        public const string LevelUp = "level_up";
        public const string FirstBattle = "first_battle";
        public const string StoreView = "store_view";
        public const string IapAttempt = "iap_attempt";
        public const string IapSuccess = "iap_success";
        public const string IapFail = "iap_fail";
        public const string ReturnD1 = "return_d1";
        public const string ReturnD7 = "return_d7";
        public const string OfferShown = "offer_shown";
        public const string OfferTapped = "offer_tapped";
        public const string RunnerResult = "runner_result";
        public const string GemShortfall = "gem_shortfall";

        public const string PropBand = "band";
        public const string PropStep = "step";
        public const string PropQuest = "quest";
        public const string PropChain = "chain";
        public const string PropLevel = "level";
        public const string PropSku = "sku";
        public const string PropResult = "result";
        public const string PropScreen = "screen";
        public const string PropReason = "reason";
        public const string PropOffer = "offer";
        public const string PropSurface = "surface";
        public const string PropSource = "source";
        public const string PropSquadPower = "squad_power";
        public const string PropRequiredPower = "required_power";
        public const string PropPowerShortfall = "power_shortfall";
        public const string PropPowerShortfallPct = "power_shortfall_pct";
        public const string PropPowerRatio = "power_ratio";
        public const string PropAction = "action";
        public const string PropCost = "cost";
        public const string PropHave = "have";
        public const string PropShortfall = "shortfall";

        /// <summary>Hard-forbidden prop keys (COPPA / Play Families): never leave the device via analytics.</summary>
        public static readonly HashSet<string> ForbiddenProps = new(StringComparer.OrdinalIgnoreCase)
        {
            "ad_id", "adid", "advertising_id", "advertisingid", "aaid", "idfa", "idfv",
            "device_id", "deviceid", "android_id", "androidid", "imei", "imsi", "mac",
            "email", "name", "display_name", "displayname", "phone", "birth_date", "birthdate",
            "birthday", "user_id", "userid", "player_id", "playerid", "token", "ip", "ip_address",
        };

        private static readonly Dictionary<string, HashSet<string>> Schema = new(StringComparer.Ordinal)
        {
            [FirstOpen] = new(StringComparer.Ordinal),
            [AgeGateShown] = new(StringComparer.Ordinal),
            [AgeGateCompleted] = new(StringComparer.Ordinal) { PropBand },
            [TutorialStepStart] = new(StringComparer.Ordinal) { PropStep },
            [TutorialStepComplete] = new(StringComparer.Ordinal) { PropStep },
            [QuestStepComplete] = new(StringComparer.Ordinal) { PropChain, PropQuest, PropStep },
            [LevelUp] = new(StringComparer.Ordinal) { PropLevel },
            [FirstBattle] = new(StringComparer.Ordinal) { PropResult },
            [StoreView] = new(StringComparer.Ordinal) { PropScreen, PropSource },
            [IapAttempt] = new(StringComparer.Ordinal) { PropSku, PropOffer, PropSurface },
            [IapSuccess] = new(StringComparer.Ordinal) { PropSku, PropOffer, PropSurface },
            [IapFail] = new(StringComparer.Ordinal) { PropSku, PropReason, PropOffer, PropSurface },
            [ReturnD1] = new(StringComparer.Ordinal),
            [ReturnD7] = new(StringComparer.Ordinal),
            [OfferShown] = new(StringComparer.Ordinal) { PropOffer, PropSurface, PropSku },
            [OfferTapped] = new(StringComparer.Ordinal) { PropOffer, PropSurface, PropSku },
            [RunnerResult] = new(StringComparer.Ordinal)
            {
                PropLevel, PropResult, PropSquadPower, PropRequiredPower,
                PropPowerShortfall, PropPowerShortfallPct, PropPowerRatio,
            },
            [GemShortfall] = new(StringComparer.Ordinal)
            {
                PropSurface, PropAction, PropCost, PropHave, PropShortfall,
            },
        };

        public static IReadOnlyCollection<string> AllNames => Schema.Keys;

        public static bool IsKnown(string eventName) => Schema.ContainsKey(eventName);

        /// <summary>
        /// Returns null when the event + props are safe to send; otherwise a short reason.
        /// Unknown event names fail. Extra props fail. Forbidden keys fail even if allow-listed by mistake.
        /// </summary>
        public static string? Validate(string eventName, IReadOnlyDictionary<string, string>? props)
        {
            if (string.IsNullOrWhiteSpace(eventName) || !Schema.TryGetValue(eventName, out var allowed))
            {
                return "unknown_event";
            }

            if (props != null)
            {
                foreach (var kv in props)
                {
                    if (ForbiddenProps.Contains(kv.Key))
                    {
                        return "forbidden_prop:" + kv.Key;
                    }

                    if (!allowed.Contains(kv.Key))
                    {
                        return "unexpected_prop:" + kv.Key;
                    }

                    if (kv.Value != null && kv.Value.Length > 64)
                    {
                        return "prop_too_long:" + kv.Key;
                    }
                }
            }

            if (eventName == AgeGateCompleted)
            {
                if (props == null || !props.TryGetValue(PropBand, out var band) || string.IsNullOrEmpty(band))
                {
                    return "band_required";
                }

                // Band only — never a birth date. Accept the IAP AgeBands strings + unknown.
                if (band is not ("unknown" or "under13" or "13plus"))
                {
                    return "bad_band";
                }
            }
            else if (eventName is OfferShown or OfferTapped)
            {
                if (props == null || !props.TryGetValue(PropOffer, out var offer) || string.IsNullOrEmpty(offer))
                {
                    return "offer_required";
                }

                if (!props.TryGetValue(PropSurface, out var surface) || string.IsNullOrEmpty(surface))
                {
                    return "surface_required";
                }
            }
            else if (eventName == RunnerResult)
            {
                if (props == null || !props.TryGetValue(PropLevel, out var lvl) || string.IsNullOrEmpty(lvl))
                {
                    return "level_required";
                }

                if (!props.TryGetValue(PropResult, out var result) || result is not ("win" or "loss"))
                {
                    return "bad_result";
                }
            }
            else if (eventName == GemShortfall)
            {
                if (props == null || !props.TryGetValue(PropSurface, out var surface) || string.IsNullOrEmpty(surface))
                {
                    return "surface_required";
                }

                if (!props.TryGetValue(PropAction, out var action) || string.IsNullOrEmpty(action))
                {
                    return "action_required";
                }
            }

            return null;
        }

        public static IReadOnlyDictionary<string, string> BandOnly(string band) =>
            new Dictionary<string, string>(StringComparer.Ordinal) { [PropBand] = band };

        public static IReadOnlyDictionary<string, string> Step(string stepId) =>
            new Dictionary<string, string>(StringComparer.Ordinal) { [PropStep] = stepId };

        public static IReadOnlyDictionary<string, string> Level(int level) =>
            new Dictionary<string, string>(StringComparer.Ordinal) { [PropLevel] = level.ToString(CultureInfo.InvariantCulture) };

        public static IReadOnlyDictionary<string, string> Sku(string sku) =>
            new Dictionary<string, string>(StringComparer.Ordinal) { [PropSku] = sku };

        public static IReadOnlyDictionary<string, string> Offer(string offerId, string surface, string? sku = null)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [PropOffer] = offerId,
                [PropSurface] = surface,
            };
            if (!string.IsNullOrEmpty(sku))
            {
                d[PropSku] = sku!;
            }

            return d;
        }

        public static IReadOnlyDictionary<string, string> RunnerOutcome(
            int level,
            bool won,
            double squadPower,
            double requiredPower,
            double shortfall,
            int shortfallPct,
            double ratio) =>
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [PropLevel] = level.ToString(CultureInfo.InvariantCulture),
                [PropResult] = won ? "win" : "loss",
                [PropSquadPower] = squadPower.ToString("0.###", CultureInfo.InvariantCulture),
                [PropRequiredPower] = requiredPower.ToString("0.###", CultureInfo.InvariantCulture),
                [PropPowerShortfall] = Math.Max(0.0, shortfall).ToString("0.###", CultureInfo.InvariantCulture),
                [PropPowerShortfallPct] = Math.Max(0, shortfallPct).ToString(CultureInfo.InvariantCulture),
                [PropPowerRatio] = ratio.ToString("0.###", CultureInfo.InvariantCulture),
            };

        public static IReadOnlyDictionary<string, string> Shortfall(string surface, string action, int cost, int have) =>
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [PropSurface] = surface,
                [PropAction] = action,
                [PropCost] = cost.ToString(CultureInfo.InvariantCulture),
                [PropHave] = have.ToString(CultureInfo.InvariantCulture),
                [PropShortfall] = Math.Max(0, cost - have).ToString(CultureInfo.InvariantCulture),
            };
    }
}
