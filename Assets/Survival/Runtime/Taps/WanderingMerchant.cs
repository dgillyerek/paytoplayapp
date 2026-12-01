#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Survival.Domain.Base;
using Survival.Domain.Economy;
using Survival.Domain.Ids;

namespace Survival.Domain.Taps
{
    public static class MerchantDealKinds
    {
        /// <summary>Pay town resources (gold, wood, food...).</summary>
        public const string Trade = "trade";

        /// <summary>Pay gems.</summary>
        public const string Gems = "gems";

        /// <summary>Real-money bundle through the store's purchase service (sandbox in dev).</summary>
        public const string Sku = "sku";

        /// <summary>A gift: no price.</summary>
        public const string Free = "free";
    }

    public sealed record MerchantDeal(
        string Id,
        string Kind,
        IReadOnlyDictionary<string, int> Price,
        IReadOnlyDictionary<string, int> Grants,
        int Weight,
        string? Sku = null,
        string? FocusResource = null);

    /// <summary>What the player is currently short of for their next village upgrade or build.</summary>
    public sealed record MerchantShortage(
        IReadOnlyDictionary<string, int> Deficits,
        string? PrimaryResource,
        string? TargetPlotId = null);

    /// <summary>Inspects the player's village and wallet to find what resource they are short of for their current upgrade.</summary>
    public static class MerchantNeeds
    {
        public static MerchantShortage ComputeShortage(BaseEconomy economy, VillageBuild? build = null)
        {
            if (economy == null)
            {
                throw new ArgumentNullException(nameof(economy));
            }

            // 1. Castle upgrade first (it gates every other building's cap).
            var hq = economy.Hq;
            if (hq != null && hq.Next != null && !hq.UnderConstruction && !economy.IsUpgrading(hq.Id))
            {
                var hqShort = DeficitFor(hq.UpgradeCost, economy.Wallet, out var primary, out _);
                if (hqShort.Count > 0)
                {
                    return new MerchantShortage(hqShort, primary, hq.Id);
                }
            }

            // 2. Otherwise pick the unlocked, non-upgrading building closest to being affordable.
            Dictionary<string, int>? bestDeficits = null;
            string? bestPrimary = null;
            string? bestPlot = null;
            var bestRatio = double.MaxValue;
            foreach (var p in economy.Plots)
            {
                if (p.Next == null || p.UnderConstruction || economy.IsUpgrading(p.Id))
                {
                    continue;
                }

                var isHq = string.Equals(p.Def.BuildingId, SurvIds.BuildingHq, StringComparison.Ordinal);
                if (!isHq && p.Next.Level > economy.HqLevel)
                {
                    continue;
                }

                var deficits = DeficitFor(p.UpgradeCost, economy.Wallet, out var primary, out var ratio);
                if (deficits.Count > 0 && ratio < bestRatio)
                {
                    bestRatio = ratio;
                    bestDeficits = deficits;
                    bestPrimary = primary;
                    bestPlot = p.Id;
                }
            }

            if (bestDeficits != null)
            {
                return new MerchantShortage(bestDeficits, bestPrimary, bestPlot);
            }

            // 3. Otherwise check unlocked buildable structures that the player cannot yet afford.
            if (build != null)
            {
                foreach (var t in build.Types)
                {
                    if (build.CountOf(t.Type) >= t.MaxCount(economy.HqLevel))
                    {
                        continue;
                    }

                    var deficits = DeficitFor(build.CostOf(t.Type), economy.Wallet, out var primary, out var ratio);
                    if (deficits.Count > 0 && ratio < bestRatio)
                    {
                        bestRatio = ratio;
                        bestDeficits = deficits;
                        bestPrimary = primary;
                        bestPlot = "build." + t.Type;
                    }
                }

                if (bestDeficits != null)
                {
                    return new MerchantShortage(bestDeficits, bestPrimary, bestPlot);
                }
            }

            // 4. If all eligible upgrades are affordable and builders are running, speed-ups are the bottleneck.
            if (economy.Timers.Active.Count > 0)
            {
                var maxMin = 0;
                foreach (var t in economy.Timers.Active)
                {
                    var m = (int)Math.Ceiling(t.Remaining(economy.Clock.Now) / 60.0);
                    if (m > maxMin)
                    {
                        maxMin = m;
                    }
                }

                if (maxMin > 0)
                {
                    return new MerchantShortage(
                        new Dictionary<string, int>(StringComparer.Ordinal) { [SurvIds.ResSpeedupM] = maxMin },
                        SurvIds.ResSpeedupM,
                        economy.Timers.Active[0].TargetId);
                }
            }

            return new MerchantShortage(new Dictionary<string, int>(StringComparer.Ordinal), null, null);
        }

        private static Dictionary<string, int> DeficitFor(
            IReadOnlyDictionary<string, int> cost,
            Wallet wallet,
            out string? primary,
            out double totalRatio)
        {
            var deficits = new Dictionary<string, int>(StringComparer.Ordinal);
            primary = null;
            var worstShare = -1.0;
            var worstAmount = -1;
            double sumCost = 0;
            double sumMissing = 0;
            foreach (var kv in cost)
            {
                if (kv.Value <= 0)
                {
                    continue;
                }

                sumCost += kv.Value;
                var have = wallet.Get(kv.Key);
                var missing = Math.Max(0, kv.Value - have);
                if (missing <= 0)
                {
                    continue;
                }

                deficits[kv.Key] = missing;
                sumMissing += missing;
                var share = (double)missing / kv.Value;
                if (share > worstShare + 1e-9 || (Math.Abs(share - worstShare) <= 1e-9 && missing > worstAmount))
                {
                    worstShare = share;
                    worstAmount = missing;
                    primary = kv.Key;
                }
            }

            totalRatio = sumCost > 0 ? sumMissing / sumCost : 0;
            return deficits;
        }
    }

    public sealed record MerchantConfig(
        double StaySeconds,
        double GapMinSeconds,
        double GapMaxSeconds,
        int FreeChancePercent,
        IReadOnlyList<MerchantDeal> Deals)
    {
        public const string BundleSku = SurvIds.SkuMerchantBundle;
        public const string MasonSku = SurvIds.SkuMerchantMason;
        public const string TimberSku = SurvIds.SkuMerchantTimber;
        public const string HarvestSku = SurvIds.SkuMerchantHarvest;
        public const string ClockmakerSku = SurvIds.SkuMerchantClockmaker;

        private static Dictionary<string, int> B(params (string id, int n)[] items)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (id, n) in items)
            {
                d[id] = n;
            }

            return d;
        }

        /// <summary>
        /// Stays 1 hour, comes back 2–5 hours after leaving, 35% of visits include one FREE gift. Each visit shows one
        /// trade (town resources), one gem deal and one rotating $1.99 real-money bundle tailored to what the player
        /// is short of for their current upgrade. Grants are town economy only.
        /// </summary>
        public static MerchantConfig Default { get; } = new MerchantConfig(
            3600,
            2 * 3600,
            5 * 3600,
            35,
            new[]
            {
                new MerchantDeal("trade_gold_speed", MerchantDealKinds.Trade, B((SurvIds.ResSoft, 3000)), B((SurvIds.ResSpeedupM, 30)), 30, null, SurvIds.ResSpeedupM),
                new MerchantDeal("trade_wood_stone", MerchantDealKinds.Trade, B((SurvIds.ResWood, 2000)), B((SurvIds.ResStone, 2500)), 25, null, SurvIds.ResStone),
                new MerchantDeal("trade_food_gold", MerchantDealKinds.Trade, B((SurvIds.ResFood, 2500)), B((SurvIds.ResSoft, 4000)), 25, null, SurvIds.ResSoft),
                new MerchantDeal("trade_stone_wood", MerchantDealKinds.Trade, B((SurvIds.ResStone, 2000)), B((SurvIds.ResWood, 2500)), 20, null, SurvIds.ResWood),
                new MerchantDeal("gems_gold", MerchantDealKinds.Gems, B((SurvIds.ResHard, 30)), B((SurvIds.ResSoft, 9000)), 30, null, SurvIds.ResSoft),
                new MerchantDeal("gems_speed", MerchantDealKinds.Gems, B((SurvIds.ResHard, 40)), B((SurvIds.ResSpeedupM, 90)), 30, null, SurvIds.ResSpeedupM),
                new MerchantDeal("gems_build", MerchantDealKinds.Gems, B((SurvIds.ResHard, 25)), B((SurvIds.ResWood, 3000), (SurvIds.ResStone, 3000)), 25, null, SurvIds.ResStone),
                new MerchantDeal("bundle_caravan", MerchantDealKinds.Sku, B(), B((SurvIds.ResHard, 150), (SurvIds.ResSoft, 12000), (SurvIds.ResSpeedupM, 60)), 25, BundleSku, SurvIds.ResSoft),
                new MerchantDeal("bundle_mason", MerchantDealKinds.Sku, B(), B((SurvIds.ResHard, 120), (SurvIds.ResStone, 8000), (SurvIds.ResSoft, 6000), (SurvIds.ResSpeedupM, 45)), 25, MasonSku, SurvIds.ResStone),
                new MerchantDeal("bundle_timber", MerchantDealKinds.Sku, B(), B((SurvIds.ResHard, 120), (SurvIds.ResWood, 8000), (SurvIds.ResSoft, 6000), (SurvIds.ResSpeedupM, 45)), 25, TimberSku, SurvIds.ResWood),
                new MerchantDeal("bundle_harvest", MerchantDealKinds.Sku, B(), B((SurvIds.ResHard, 120), (SurvIds.ResFood, 8000), (SurvIds.ResSoft, 6000), (SurvIds.ResSpeedupM, 45)), 20, HarvestSku, SurvIds.ResFood),
                new MerchantDeal("bundle_clockmaker", MerchantDealKinds.Sku, B(), B((SurvIds.ResHard, 100), (SurvIds.ResSpeedupM, 150), (SurvIds.ResSoft, 4000)), 20, ClockmakerSku, SurvIds.ResSpeedupM),
                new MerchantDeal("free_gold", MerchantDealKinds.Free, B(), B((SurvIds.ResSoft, 1500)), 40),
                new MerchantDeal("free_speed", MerchantDealKinds.Free, B(), B((SurvIds.ResSpeedupM, 15)), 30),
                new MerchantDeal("free_food", MerchantDealKinds.Free, B(), B((SurvIds.ResFood, 1200)), 30),
            });
    }

    public sealed class MerchantOffer
    {
        public MerchantOffer(MerchantDeal deal, bool bought = false)
        {
            Deal = deal;
            Bought = bought;
        }

        public MerchantDeal Deal { get; }
        public bool Bought { get; internal set; }
        public bool IsFree => Deal.Kind == MerchantDealKinds.Free;
    }

    public enum MerchantBuy
    {
        Ok,
        NotHere,
        NoSuchOffer,
        AlreadyBought,
        CannotAfford,
        UseStore,
    }

    /// <summary>
    /// The Wandering Merchant: a caravan that parks in the village for an hour at random real-time intervals with
    /// three one-off offers (a trade, a gem deal, a real-money bundle); some visits swap the trade or gem deal for a
    /// FREE gift. Offline-safe: <see cref="Tick"/> catches up on visits that came and went while the app was closed.
    /// </summary>
    public sealed class WanderingMerchant
    {
        private readonly Func<double> _now;
        private readonly Random _rng;
        private readonly List<MerchantOffer> _offers = new List<MerchantOffer>();

        public WanderingMerchant(MerchantConfig config, Func<double> now, int seed, Func<MerchantShortage?>? shortageProvider = null)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _now = now ?? throw new ArgumentNullException(nameof(now));
            ShortageProvider = shortageProvider;
            _rng = new Random(seed);
            ArrivesAt = _now();
            LeavesAt = ArrivesAt + Config.StaySeconds;
            Roll();
        }

        public MerchantConfig Config { get; }
        public Func<MerchantShortage?>? ShortageProvider { get; set; }
        public double ArrivesAt { get; private set; }
        public double LeavesAt { get; private set; }
        public double Now => _now();
        public bool IsHere => Now >= ArrivesAt && Now < LeavesAt;
        public double SecondsLeft => Math.Max(0, LeavesAt - Now);
        public double SecondsUntilArrival => Math.Max(0, ArrivesAt - Now);
        public IReadOnlyList<MerchantOffer> Offers => _offers;

        /// <summary>Deal id of the last paid bundle rolled, so consecutive visits rotate instead of repeating the same caravan.</summary>
        public string? LastSkuDealId { get; private set; }

        /// <summary>Primary upgrade-shortage resource this visit leaned toward, if personalization was active.</summary>
        public string? TailoredResource { get; private set; }

        public bool HasFreeWaiting
        {
            get
            {
                if (!IsHere)
                {
                    return false;
                }

                foreach (var o in _offers)
                {
                    if (o.IsFree && !o.Bought)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Advance visits. True when a new visit was scheduled (offers changed).</summary>
        public bool Tick()
        {
            var changed = false;
            var minStep = Config.GapMinSeconds + Config.StaySeconds;
            if (minStep <= 0)
            {
                return false;
            }

            var now = Now;
            if (double.IsNaN(LeavesAt) || double.IsInfinity(LeavesAt) || now - LeavesAt > minStep * 64)
            {
                // Corrupt/zeroed/ancient timestamp: jump near current time instead of looping synchronously.
                var gap = Config.GapMinSeconds + _rng.NextDouble() * Math.Max(0, Config.GapMaxSeconds - Config.GapMinSeconds);
                ArrivesAt = now + gap;
                LeavesAt = ArrivesAt + Config.StaySeconds;
                Roll();
                return true;
            }

            var guard = 0;
            while (now >= LeavesAt && guard++ < 128)
            {
                var gap = Config.GapMinSeconds + _rng.NextDouble() * Math.Max(0, Config.GapMaxSeconds - Config.GapMinSeconds);
                ArrivesAt = LeavesAt + gap;
                LeavesAt = ArrivesAt + Config.StaySeconds;
                Roll();
                changed = true;
            }

            return changed;
        }

        /// <summary>Buy a trade, gem deal or free gift. Spends from <paramref name="wallet"/>; caller grants the returned bag.</summary>
        public MerchantBuy TryBuy(int index, Wallet wallet, out IReadOnlyDictionary<string, int>? grants)
        {
            grants = null;
            var check = Check(index);
            if (check != MerchantBuy.Ok)
            {
                return check;
            }

            var offer = _offers[index];
            if (offer.Deal.Kind == MerchantDealKinds.Sku)
            {
                return MerchantBuy.UseStore;
            }

            if (offer.Deal.Price.Count > 0 && !wallet.TrySpend(offer.Deal.Price))
            {
                return MerchantBuy.CannotAfford;
            }

            offer.Bought = true;
            grants = offer.Deal.Grants;
            return MerchantBuy.Ok;
        }

        /// <summary>Whether an offer can be bought right now (before starting a store purchase).</summary>
        public MerchantBuy Check(int index)
        {
            if (!IsHere)
            {
                return MerchantBuy.NotHere;
            }

            if (index < 0 || index >= _offers.Count)
            {
                return MerchantBuy.NoSuchOffer;
            }

            return _offers[index].Bought ? MerchantBuy.AlreadyBought : MerchantBuy.Ok;
        }

        /// <summary>Record a successful store purchase of the bundle. Caller grants the deal's bag.</summary>
        public bool MarkBought(int index)
        {
            if (index < 0 || index >= _offers.Count || _offers[index].Bought)
            {
                return false;
            }

            _offers[index].Bought = true;
            return true;
        }

        private void Roll()
        {
            var shortage = ShortageProvider?.Invoke();
            TailoredResource = shortage?.PrimaryResource;
            _offers.Clear();
            _offers.Add(new MerchantOffer(PickOf(MerchantDealKinds.Trade, shortage)));
            _offers.Add(new MerchantOffer(PickOf(MerchantDealKinds.Gems, shortage)));
            var skuDeal = PickOf(MerchantDealKinds.Sku, shortage);
            LastSkuDealId = skuDeal.Id;
            _offers.Add(new MerchantOffer(skuDeal));
            if (_rng.Next(100) < Config.FreeChancePercent)
            {
                _offers[_rng.Next(2)] = new MerchantOffer(PickOf(MerchantDealKinds.Free, shortage));
            }
        }

        private MerchantDeal PickOf(string kind, MerchantShortage? shortage)
        {
            var all = new List<MerchantDeal>();
            foreach (var d in Config.Deals)
            {
                if (d.Kind == kind)
                {
                    all.Add(d);
                }
            }

            if (all.Count == 0)
            {
                throw new InvalidOperationException("Merchant has no deals of kind " + kind);
            }

            // Paid bundles rotate between visits: skip the previous visit's bundle whenever alternatives exist.
            var pool = all;
            if (kind == MerchantDealKinds.Sku && all.Count > 1 && !string.IsNullOrEmpty(LastSkuDealId))
            {
                pool = new List<MerchantDeal>(all.Count - 1);
                foreach (var d in all)
                {
                    if (!string.Equals(d.Id, LastSkuDealId, StringComparison.Ordinal))
                    {
                        pool.Add(d);
                    }
                }

                if (pool.Count == 0)
                {
                    pool = all;
                }
            }

            var weights = new List<int>(pool.Count);
            foreach (var d in pool)
            {
                weights.Add(EffectiveWeight(d, shortage));
            }

            return pool[TapKit.Pick(weights, _rng)];
        }

        private static int EffectiveWeight(MerchantDeal deal, MerchantShortage? shortage)
        {
            var w = Math.Max(1, deal.Weight);
            if (shortage == null || shortage.Deficits.Count == 0)
            {
                return w;
            }

            var primary = shortage.PrimaryResource;
            if (deal.Kind == MerchantDealKinds.Sku)
            {
                // Paid bundle leans heavily toward the player's top upgrade shortage (matched by specialty resource first).
                if (primary != null && string.Equals(deal.FocusResource, primary, StringComparison.Ordinal))
                {
                    return w * 8;
                }

                if (deal.FocusResource != null && shortage.Deficits.ContainsKey(deal.FocusResource))
                {
                    return w * 4;
                }

                return w;
            }

            if (primary != null && deal.Grants.ContainsKey(primary))
            {
                w *= 4;
            }
            else
            {
                foreach (var res in shortage.Deficits.Keys)
                {
                    if (deal.Grants.ContainsKey(res))
                    {
                        w *= 2;
                        break;
                    }
                }
            }

            // Don't heavily push a trade that asks the player to spend the exact resource they are most short of.
            if (deal.Kind == MerchantDealKinds.Trade && primary != null && deal.Price.ContainsKey(primary))
            {
                w = Math.Max(1, w / 4);
            }

            return w;
        }

        private MerchantDeal? Find(string id)
        {
            foreach (var d in Config.Deals)
            {
                if (d.Id == id)
                {
                    return d;
                }
            }

            return null;
        }

        // ---------- save ----------

        public const string PrefsKey = "survival.taps.merchant.v1";

        public string Capture()
        {
            var sb = new StringBuilder("{\"v\":1,\"arrives\":");
            TapKit.Num(sb, ArrivesAt).Append(",\"leaves\":");
            TapKit.Num(sb, LeavesAt).Append(",\"offers\":[");
            for (var i = 0; i < _offers.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append("{\"id\":");
                TapKit.Str(sb, _offers[i].Deal.Id).Append(",\"bought\":").Append(_offers[i].Bought ? "true" : "false").Append('}');
            }

            sb.Append("]");
            if (!string.IsNullOrEmpty(LastSkuDealId))
            {
                sb.Append(",\"last_sku\":");
                TapKit.Str(sb, LastSkuDealId!);
            }

            if (!string.IsNullOrEmpty(TailoredResource))
            {
                sb.Append(",\"tailored\":");
                TapKit.Str(sb, TailoredResource!);
            }

            return sb.Append("}").ToString();
        }

        public bool Apply(string? json)
        {
            var o = TapKit.ParseObj(json);
            if (o == null)
            {
                return false;
            }

            var offers = new List<MerchantOffer>();
            foreach (var item in TapKit.Items(o, "offers"))
            {
                var deal = Find(TapKit.S(item, "id") ?? "");
                if (deal != null)
                {
                    offers.Add(new MerchantOffer(deal, TapKit.B(item, "bought")));
                }
            }

            if (offers.Count == 0)
            {
                return false;
            }

            _offers.Clear();
            _offers.AddRange(offers);
            LastSkuDealId = TapKit.S(o, "last_sku");
            if (string.IsNullOrEmpty(LastSkuDealId))
            {
                foreach (var off in _offers)
                {
                    if (off.Deal.Kind == MerchantDealKinds.Sku)
                    {
                        LastSkuDealId = off.Deal.Id;
                        break;
                    }
                }
            }

            TailoredResource = TapKit.S(o, "tailored");
            ArrivesAt = TapKit.D(o, "arrives", Now);
            LeavesAt = TapKit.D(o, "leaves", ArrivesAt + Config.StaySeconds);
            Tick();
            return true;
        }
    }
}
