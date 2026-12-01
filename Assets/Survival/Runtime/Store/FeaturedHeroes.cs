#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Survival.Domain.Campaign;
using Survival.Domain.Ids;
using Survival.Domain.Serialization;

namespace Survival.Domain.Store
{
    /// <summary>One featured-hero bundle: fixed Play Console SKU, unlock + shards.</summary>
    public sealed record FeaturedHeroDef(string HeroId, string OfferId, string Sku, int Shards, double Usd);

    /// <summary>
    /// featured_heroes.json: weekly rotate through unowned heroes. Each hero has its own $9.99 SKU
    /// (Play Console needs fixed product ids). Grants are unlock (entitlement) + shard:&lt;hero&gt;.
    /// </summary>
    public sealed class FeaturedHeroCatalog
    {
        public const string FileName = "featured_heroes.json";
        public const double DefaultUsd = 9.99;
        public static readonly DateTime WeekEpochUtc = new(1970, 1, 5, 0, 0, 0, DateTimeKind.Utc); // Monday

        public string StoreId { get; private init; } = SurvIds.StoreFeaturedHeroes;
        public double Usd { get; private init; } = DefaultUsd;
        public IReadOnlyList<FeaturedHeroDef> Heroes { get; private init; } = Array.Empty<FeaturedHeroDef>();

        public FeaturedHeroDef? ByOffer(string offerId) => Heroes.FirstOrDefault(h => h.OfferId == offerId);

        public FeaturedHeroDef? ByHero(string heroId) => Heroes.FirstOrDefault(h => h.HeroId == heroId);

        /// <summary>Week index from a UTC instant (Monday-aligned from <see cref="WeekEpochUtc"/>).</summary>
        public static int WeekIndex(DateTime utc)
        {
            var days = (utc.ToUniversalTime().Date - WeekEpochUtc.Date).TotalDays;
            return days < 0 ? 0 : (int)(days / 7.0);
        }

        /// <summary>Week index from a game-clock unix-seconds reading (<see cref="Clock.WallClock"/>).</summary>
        public static int WeekIndex(double unixSeconds)
        {
            var fromUnix = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Math.Max(0, unixSeconds));
            return WeekIndex(fromUnix);
        }

        public static FeaturedHeroCatalog Parse(string json)
        {
            var root = LayoutJson.Root(json, FileName);
            var usd = root.TryGet("usd", out var un) && un is JsonNode.Num n ? n.Value : DefaultUsd;
            if (usd <= 0)
            {
                throw new FormatException(FileName + ": usd must be above 0.");
            }

            var heroes = new List<FeaturedHeroDef>();
            foreach (var h in LayoutJson.Objs(root, "heroes"))
            {
                var heroId = LayoutJson.Str(h, "hero");
                var offer = LayoutJson.OptStr(h, "offer", SurvIds.OfferHeroBundlePrefix + heroId.Replace("hero.", "", StringComparison.Ordinal));
                var sku = LayoutJson.OptStr(h, "sku", SurvIds.SkuHeroBundlePrefix + heroId.Replace("hero.", "", StringComparison.Ordinal));
                var shards = LayoutJson.OptInt(h, "shards", 40);
                if (shards < 0)
                {
                    throw new FormatException(FileName + ": shards must be >= 0 for " + heroId);
                }

                heroes.Add(new FeaturedHeroDef(heroId, offer, sku, shards, usd));
            }

            if (heroes.Count == 0)
            {
                throw new FormatException(FileName + ": needs at least one hero.");
            }

            return new FeaturedHeroCatalog
            {
                StoreId = LayoutJson.OptStr(root, "store", SurvIds.StoreFeaturedHeroes),
                Usd = usd,
                Heroes = heroes
            };
        }

        /// <summary>
        /// Among heroes not yet owned, pick by week index into the rotation. When every listed hero is owned, returns null
        /// (UI hides the featured slot).
        /// </summary>
        public FeaturedHeroDef? Featured(IEnumerable<string> ownedHeroIds, int weekIndex)
        {
            var owned = new HashSet<string>(ownedHeroIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            var unowned = Heroes.Where(h => !owned.Contains(h.HeroId)).ToList();
            if (unowned.Count == 0)
            {
                return null;
            }

            var i = weekIndex % unowned.Count;
            if (i < 0)
            {
                i += unowned.Count;
            }

            return unowned[i];
        }
    }

    /// <summary>Featured hero bundle shop: weekly unowned hero, $9.99 unlock + shards through the store.</summary>
    public sealed class FeaturedHeroShop
    {
        public FeaturedHeroShop(FeaturedHeroCatalog catalog, StoreSystem store, CampaignSession campaign)
        {
            Catalog = catalog;
            Store = store;
            Campaign = campaign;
        }

        public FeaturedHeroCatalog Catalog { get; }
        public StoreSystem Store { get; }
        public CampaignSession Campaign { get; }

        public FeaturedHeroDef? Current(double unixSeconds) =>
            Catalog.Featured(Campaign.Roster.OwnedIds(), FeaturedHeroCatalog.WeekIndex(unixSeconds));

        public FeaturedHeroDef? Current(DateTime utc) =>
            Catalog.Featured(Campaign.Roster.OwnedIds(), FeaturedHeroCatalog.WeekIndex(utc));

        public OfferDef? OfferOf(FeaturedHeroDef def) => Store.FindOffer(def.OfferId);

        public string PriceLabel(FeaturedHeroDef def) =>
            Store.ProductFor(def.Sku)?.PriceLabel is { Length: > 0 } label
                ? label
                : "$" + def.Usd.ToString("0.00", CultureInfo.InvariantCulture);

        public void Buy(string offerId, Action<PurchaseOutcome> done)
        {
            var def = Catalog.ByOffer(offerId);
            if (def == null)
            {
                done(new PurchaseOutcome(false, "", "", "store.unknown_offer"));
                return;
            }

            if (Campaign.Roster.IsOwned(def.HeroId) || Campaign.HasBought(offerId))
            {
                done(new PurchaseOutcome(false, Store.ProductFor(def.Sku)?.ProductId ?? "", "", "store.already_bought"));
                return;
            }

            if (!ReferenceEquals(Store.Wallet, Campaign.Wallet))
            {
                throw new InvalidOperationException("Featured hero grants into the store wallet; it must be the campaign's wallet.");
            }

            Store.BuySku(offerId, outcome =>
            {
                if (outcome.Ok && outcome.Unlocks(Store.Purchases.IsSandbox))
                {
                    var grants = outcome.WalletGrants(OfferOf(def)?.Grants ?? PurchaseOutcome.NoGrants, Store.Purchases.IsSandbox);
                    CampaignGrants.ApplyExtras(Campaign, grants);
                    Campaign.Roster.GrantOwn(def.HeroId);
                    Campaign.MarkBought(offerId);
                    Campaign.Touch();
                }

                done(outcome);
            });
        }
    }
}
