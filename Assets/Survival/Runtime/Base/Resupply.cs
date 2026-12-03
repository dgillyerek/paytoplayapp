#nullable enable
using System;
using System.Collections.Generic;
using Survival.Domain.Economy;
using Survival.Domain.Ids;

namespace Survival.Domain.Base
{
    /// <summary>
    /// One resource a War Chest can hold: with <see cref="Chance"/> it rolls between <see cref="Min"/> and <see cref="Max"/>
    /// times the Castle's current upgrade cost in <see cref="ScaleFrom"/> (so chests keep pace with the Castle).
    /// </summary>
    public sealed record ChestRoll(string Resource, string ScaleFrom, double Chance, double Min, double Max);

    /// <summary>What a War Chest can hold (base_economy.json "war_chest").</summary>
    public sealed record WarChestRules(IReadOnlyList<ChestRoll> Rolls, int Floor)
    {
        public static readonly WarChestRules Default = new(
            new[]
            {
                new ChestRoll(SurvIds.ResSoft, SurvIds.ResSoft, 0.9, 0.05, 0.12),
                new ChestRoll(SurvIds.ResStone, SurvIds.ResStone, 0.75, 0.05, 0.12),
                new ChestRoll(SurvIds.ResWood, SurvIds.ResWood, 0.75, 0.05, 0.12),
                new ChestRoll(SurvIds.ResFood, SurvIds.ResSoft, 0.45, 0.03, 0.08),
            },
            50);
    }

    /// <summary>
    /// Supply Market prices (base_economy.json "supply_market"): gems per unit of each resource; single-resource packs are
    /// <see cref="PackShares"/> of the Castle's upgrade cost in that resource at <see cref="PackDiscounts"/>; bundles of
    /// every Castle resource are <see cref="BundleShares"/> of the whole cost at <see cref="BundleDiscounts"/>.
    /// "Fill the gap" (exactly what is missing) is full price.
    /// </summary>
    public sealed record SupplyRules(
        IReadOnlyDictionary<string, double> GemsPerUnit,
        IReadOnlyDictionary<string, string> ScaleFrom,
        IReadOnlyList<double> PackShares,
        IReadOnlyList<double> PackDiscounts,
        IReadOnlyList<double> BundleShares,
        IReadOnlyList<double> BundleDiscounts,
        int MinPack)
    {
        public static readonly SupplyRules Default = new(
            new Dictionary<string, double>(StringComparer.Ordinal)
            {
                [SurvIds.ResSoft] = 0.004,
                [SurvIds.ResStone] = 0.005,
                [SurvIds.ResWood] = 0.005,
                [SurvIds.ResFood] = 0.004,
            },
            new Dictionary<string, string>(StringComparer.Ordinal) { [SurvIds.ResFood] = SurvIds.ResSoft },
            new[] { 0.1, 0.5, 1.0 },
            new[] { 1.0, 0.9, 0.8 },
            new[] { 0.25, 1.0 },
            new[] { 0.9, 0.75 },
            100);

        public double Rate(string resourceId) => GemsPerUnit.TryGetValue(resourceId, out var r) ? r : 0;

        public string ScaleOf(string resourceId) => ScaleFrom.TryGetValue(resourceId, out var s) ? s : resourceId;
    }

    public static class SupplyOfferKinds
    {
        /// <summary>Exactly what the upgrade is missing.</summary>
        public const string Gap = "gap";

        /// <summary>Every Castle resource at once.</summary>
        public const string Bundle = "bundle";

        /// <summary>One resource.</summary>
        public const string Pack = "pack";
    }

    /// <summary>A Supply Market row, priced in gems. <see cref="Tier"/> is 0 for the smallest size of its kind.</summary>
    public sealed record SupplyOffer(string Id, string Kind, string? Resource, int Tier, IReadOnlyDictionary<string, int> Grants, int Gems, int SavePercent);

    /// <summary>
    /// Out of resources for an upgrade (Derek 2026-12-02): winning a battle or a runner level drops War Chests
    /// (<see cref="SurvIds.ResWarChest"/>, a count in the wallet). Short on an upgrade, the player opens chests (each holds
    /// a random amount of resources, sized to the Castle's current upgrade) until it is covered; out of chests, the Supply
    /// Market sells exactly what is missing, a bundle of every Castle resource, or packs of one resource, all for gems.
    /// </summary>
    public sealed class Resupply
    {
        /// <summary>Chests a won battle drops.</summary>
        public const int PerBattleWin = 1;

        /// <summary>Chests a won runner level drops.</summary>
        public const int PerRunnerWin = 1;

        /// <summary>Resources the Supply Market sells, in tab order.</summary>
        public static readonly string[] MarketResources = { SurvIds.ResSoft, SurvIds.ResStone, SurvIds.ResWood, SurvIds.ResFood };

        private readonly Random _rng;

        public Resupply(WarChestRules chests, SupplyRules market, Wallet wallet, BaseEconomy baseEconomy, Random? rng = null)
        {
            Chests = chests ?? throw new ArgumentNullException(nameof(chests));
            Market = market ?? throw new ArgumentNullException(nameof(market));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            Base = baseEconomy ?? throw new ArgumentNullException(nameof(baseEconomy));
            _rng = rng ?? new Random();
        }

        public WarChestRules Chests { get; }
        public SupplyRules Market { get; }
        public Wallet Wallet { get; }
        public BaseEconomy Base { get; }

        /// <summary>Unopened War Chests.</summary>
        public int ChestCount => Wallet.Get(SurvIds.ResWarChest);

        /// <summary>Fired per chest opened, with what it held (already in the wallet).</summary>
        public event Action<IReadOnlyDictionary<string, int>>? ChestOpened;

        /// <summary>Fired per Supply Market purchase (offer, gems paid).</summary>
        public event Action<SupplyOffer>? Bought;

        /// <summary>
        /// The Castle's current upgrade cost (its last one once maxed): the yardstick chests and packs are sized by.
        /// Food has no Castle cost, so rules map it onto gold.
        /// </summary>
        public IReadOnlyDictionary<string, int> Scale()
        {
            var hq = Base.Hq;
            if (hq == null)
            {
                return new Dictionary<string, int>(StringComparer.Ordinal);
            }

            var levels = hq.Def.Levels;
            for (var i = Math.Min(hq.Level, levels.Count) - 1; i >= 0; i--)
            {
                if (levels[i].UpgradeCost.Count > 0)
                {
                    return levels[i].UpgradeCost;
                }
            }

            return new Dictionary<string, int>(StringComparer.Ordinal);
        }

        /// <summary>What <paramref name="cost"/> needs beyond the wallet (empty when affordable).</summary>
        public Dictionary<string, int> Shortfall(IReadOnlyDictionary<string, int> cost)
        {
            var missing = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in cost)
            {
                var gap = pair.Value - Wallet.Get(pair.Key);
                if (gap > 0)
                {
                    missing[pair.Key] = gap;
                }
            }

            return missing;
        }

        /// <summary>What <paramref name="plotId"/>'s next level needs beyond the wallet (empty when affordable or maxed).</summary>
        public Dictionary<string, int> ShortfallFor(string plotId) =>
            Base.Find(plotId) is { Next: not null } p ? Shortfall(p.UpgradeCost) : new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Roll one chest's contents (nothing granted). Always holds at least one resource.</summary>
        public static Dictionary<string, int> Roll(WarChestRules rules, IReadOnlyDictionary<string, int> scale, Random rng)
        {
            var got = new Dictionary<string, int>(StringComparer.Ordinal);
            ChestRoll? best = null;
            foreach (var r in rules.Rolls)
            {
                if (best == null || r.Chance > best.Chance)
                {
                    best = r;
                }

                if (rng.NextDouble() < r.Chance)
                {
                    Add(got, r, scale, rng, rules.Floor);
                }
            }

            if (got.Count == 0 && best != null)
            {
                Add(got, best, scale, rng, rules.Floor);
            }

            return got;
        }

        /// <summary>Open one War Chest into the wallet. Null when there are none.</summary>
        public IReadOnlyDictionary<string, int>? OpenOne()
        {
            if (!Wallet.TrySpend(SurvIds.ResWarChest, 1))
            {
                return null;
            }

            var got = Roll(Chests, Scale(), _rng);
            Wallet.Grant(got);
            ChestOpened?.Invoke(got);
            return got;
        }

        /// <summary>
        /// Open chests one at a time until <paramref name="cost"/> is affordable or none are left. Returns each chest's
        /// contents (empty when nothing was opened: already affordable, or no chests).
        /// </summary>
        public List<IReadOnlyDictionary<string, int>> OpenFor(IReadOnlyDictionary<string, int> cost)
        {
            var opened = new List<IReadOnlyDictionary<string, int>>();
            while (Shortfall(cost).Count > 0 && OpenOne() is { } got)
            {
                opened.Add(got);
            }

            return opened;
        }

        /// <summary>Gems for <paramref name="grants"/> at full price times <paramref name="discount"/> (at least 1 for anything).</summary>
        public int PriceOf(IReadOnlyDictionary<string, int> grants, double discount = 1.0)
        {
            var sum = 0.0;
            foreach (var pair in grants)
            {
                sum += pair.Value * Market.Rate(pair.Key);
            }

            return sum <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(sum * discount - 1e-9));
        }

        /// <summary>"Fill the gap": exactly <paramref name="shortfall"/> at full price, or null when nothing is missing.</summary>
        public SupplyOffer? GapOffer(IReadOnlyDictionary<string, int> shortfall)
        {
            var grants = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in shortfall)
            {
                if (pair.Value > 0 && Market.Rate(pair.Key) > 0)
                {
                    grants[pair.Key] = pair.Value;
                }
            }

            return grants.Count == 0 ? null : new SupplyOffer("supply.gap", SupplyOfferKinds.Gap, null, 0, grants, PriceOf(grants), 0);
        }

        /// <summary>Bundles of every Castle resource, smallest first.</summary>
        public List<SupplyOffer> Bundles()
        {
            var scale = Scale();
            var list = new List<SupplyOffer>();
            for (var i = 0; i < Market.BundleShares.Count; i++)
            {
                var grants = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var pair in scale)
                {
                    if (Market.Rate(pair.Key) > 0)
                    {
                        grants[pair.Key] = Nice(Math.Max(Market.MinPack, pair.Value * Market.BundleShares[i]));
                    }
                }

                if (grants.Count > 0)
                {
                    var discount = At(Market.BundleDiscounts, i);
                    list.Add(new SupplyOffer("supply.bundle." + i, SupplyOfferKinds.Bundle, null, i, grants, PriceOf(grants, discount), Save(discount)));
                }
            }

            return list;
        }

        /// <summary>Packs of <paramref name="resourceId"/> alone, smallest first.</summary>
        public List<SupplyOffer> Packs(string resourceId)
        {
            var list = new List<SupplyOffer>();
            if (Market.Rate(resourceId) <= 0)
            {
                return list;
            }

            var scale = Scale();
            var basis = scale.TryGetValue(Market.ScaleOf(resourceId), out var b) ? b : 0;
            for (var i = 0; i < Market.PackShares.Count; i++)
            {
                var amount = Nice(Math.Max(Market.MinPack, basis * Market.PackShares[i]));
                var grants = new Dictionary<string, int>(StringComparer.Ordinal) { [resourceId] = amount };
                var discount = At(Market.PackDiscounts, i);
                list.Add(new SupplyOffer("supply.pack." + resourceId + "." + i, SupplyOfferKinds.Pack, resourceId, i, grants, PriceOf(grants, discount), Save(discount)));
            }

            return list;
        }

        /// <summary>Gems still needed to buy <paramref name="offer"/> (0 when affordable).</summary>
        public int GemShortfall(SupplyOffer offer) => Math.Max(0, offer.Gems - Wallet.Get(SurvIds.ResHard));

        /// <summary>Pay the gems and grant the offer. False (nothing changes) when gems fall short.</summary>
        public bool TryBuy(SupplyOffer offer)
        {
            if (offer.Gems <= 0 || !Wallet.TrySpend(SurvIds.ResHard, offer.Gems))
            {
                return false;
            }

            Wallet.Grant(offer.Grants);
            Bought?.Invoke(offer);
            return true;
        }

        /// <summary>Round to a tidy shop number: tens under 1,000, else two significant figures.</summary>
        public static int Nice(double value)
        {
            if (value <= 0)
            {
                return 0;
            }

            if (value < 1000)
            {
                return Math.Max(10, (int)(Math.Round(value / 10.0) * 10));
            }

            var step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
            var n = Math.Round(value / step) * step;
            return n >= int.MaxValue ? int.MaxValue : (int)n;
        }

        private static void Add(Dictionary<string, int> got, ChestRoll r, IReadOnlyDictionary<string, int> scale, Random rng, int floor)
        {
            var basis = scale.TryGetValue(r.ScaleFrom, out var b) ? b : 0;
            var share = r.Min + (rng.NextDouble() * Math.Max(0, r.Max - r.Min));
            var amount = Nice(Math.Max(floor, basis * share));
            got.TryGetValue(r.Resource, out var have);
            got[r.Resource] = have + amount;
        }

        private static double At(IReadOnlyList<double> list, int i) => list.Count == 0 ? 1.0 : list[Math.Min(i, list.Count - 1)];

        private static int Save(double discount) => (int)Math.Round((1.0 - discount) * 100);
    }
}
