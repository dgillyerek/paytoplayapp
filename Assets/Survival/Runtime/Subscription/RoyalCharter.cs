#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Campaign;
using Survival.Domain.Clock;
using Survival.Domain.Economy;
using Survival.Domain.Ids;
using Survival.Domain.Serialization;
using Survival.Domain.Store;

namespace Survival.Domain.Subscription
{
    /// <summary>
    /// Monthly subscription ("Royal Charter"):
    /// 1) Daily gem stipend (<see cref="DailyGems"/> gems per local calendar day while subscribed),
    /// 2) Second builder slot active while subscribed,
    /// 3) Farms collect themselves automatically while subscribed.
    /// Saved in royal_charter.json next to daily_login.json and crusade_banner.json.
    /// </summary>
    public sealed class RoyalCharter
    {
        public const string FileName = "royal_charter.json";
        public const string StoreId = "store.royal_charter";
        public const string OfferId = "offer.royal_charter";
        public const string Sku = SurvIds.SkuRoyalCharter;
        public const string FallbackPrice = "$4.99/mo";
        public const string FallbackProductId = "com.brightmoatstudios.kingdomdefense.royal_charter";

        public const double PeriodSeconds = 30 * 86400.0;
        public const int DailyGems = 50;
        private const double DaySeconds = 86400.0;

        public RoyalCharter(IGameClock clock, double utcOffsetSeconds = 0)
        {
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            UtcOffsetSeconds = utcOffsetSeconds;
        }

        public IGameClock Clock { get; }

        /// <summary>Local time offset (seconds east of UTC) so the daily gem claim flips at local midnight.</summary>
        public double UtcOffsetSeconds { get; set; }

        /// <summary>Clock epoch seconds when the active monthly subscription expires; 0 when not subscribed.</summary>
        public double ExpiresAt { get; private set; }

        /// <summary>Local calendar day number of the last daily gem claim (-1 = never).</summary>
        public long LastClaimDay { get; private set; } = -1;

        /// <summary>Total daily gem stipends claimed.</summary>
        public int TotalClaims { get; private set; }

        public event Action? Changed;

        public bool IsActive => Clock.Now < ExpiresAt;

        public double SecondsLeft => Math.Max(0, ExpiresAt - Clock.Now);

        public int DaysLeft => IsActive ? (int)Math.Ceiling(SecondsLeft / DaySeconds) : 0;

        public long Today => (long)Math.Floor((Clock.Now + UtcOffsetSeconds) / DaySeconds);

        public bool CanClaimDaily => IsActive && Today != LastClaimDay;

        public double SecondsUntilNextClaim => CanClaimDaily
            ? 0
            : Math.Max(0, ((Today + 1) * DaySeconds) - (Clock.Now + UtcOffsetSeconds));

        /// <summary>
        /// Activate or renew the subscription. When <paramref name="expiresAt"/> is supplied (server-validated expiry),
        /// extends to at least that timestamp; otherwise extends by <see cref="PeriodSeconds"/> from now or current expiry.
        /// </summary>
        public void Activate(double? expiresAt = null)
        {
            var next = expiresAt.HasValue && expiresAt.Value > Clock.Now
                ? Math.Max(ExpiresAt, expiresAt.Value)
                : Math.Max(Clock.Now, ExpiresAt) + PeriodSeconds;
            if (next <= ExpiresAt)
            {
                return;
            }

            ExpiresAt = next;
            Changed?.Invoke();
        }

        /// <summary>Revoke the subscription (e.g. refund or expiry confirmed by store).</summary>
        public void Revoke()
        {
            if (ExpiresAt <= 0)
            {
                return;
            }

            ExpiresAt = 0;
            Changed?.Invoke();
        }

        /// <summary>Claim today's daily gems into <paramref name="wallet"/>. Returns null if inactive or already claimed today.</summary>
        public IReadOnlyDictionary<string, int>? ClaimDaily(Wallet wallet)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (!CanClaimDaily)
            {
                return null;
            }

            var reward = new Dictionary<string, int>(StringComparer.Ordinal) { [SurvIds.ResHard] = DailyGems };
            wallet.Grant(reward);
            LastClaimDay = Today;
            TotalClaims++;
            Changed?.Invoke();
            return reward;
        }

        public static OfferDef SubscriptionOffer() =>
            new OfferDef(OfferId, OfferKinds.Sku, Sku, new Dictionary<string, int>(), new Dictionary<string, int>(), "subscription");

        public static StoreSystem MakeStore(ProductDef? product, ISkuPurchaseService purchases, Wallet wallet) =>
            new StoreSystem(
                new[] { new StoreDef(StoreId, new[] { SubscriptionOffer() }) },
                new Dictionary<string, ProductDef> { [Sku] = product ?? new ProductDef(Sku, FallbackProductId, FallbackPrice) },
                purchases,
                wallet);

        public string Save()
        {
            var w = new JsonWriter();
            w.Begin();
            w.Field("version", 1);
            w.Field("expires_at", ExpiresAt);
            w.Field("last_day", (double)LastClaimDay);
            w.Field("total_claims", TotalClaims);
            w.End();
            return w.ToString();
        }

        public bool Load(string json)
        {
            try
            {
                if (JsonRead.Parse(json) is not JsonNode.Obj o)
                {
                    return false;
                }

                ExpiresAt = Math.Max(0, CampaignCatalog.Num(o, "expires_at", 0));
                LastClaimDay = (long)CampaignCatalog.Num(o, "last_day", -1);
                TotalClaims = Math.Max(0, CampaignCatalog.Int(o, "total_claims", 0));
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
