using Survival.Domain.Base;
using Survival.Domain.Campaign;
using Survival.Domain.Catalog;
using Survival.Domain.Clock;
using Survival.Domain.Ids;
using Survival.Domain.Session;

namespace Survival.Domain.Tests;

/// <summary>War Chests and the Supply Market (Derek 2026-12-02): what an upgrade short on resources can fall back on.</summary>
public sealed class ResupplyTests
{
    private static HookSession NewHook(int seed = 7) => Hook.Session(new ManualClock(0), seed: seed).Hook!;

    private static void Empty(HookSession hook)
    {
        foreach (var res in new[] { SurvIds.ResSoft, SurvIds.ResStone, SurvIds.ResWood, SurvIds.ResFood, SurvIds.ResHard, SurvIds.ResWarChest })
        {
            hook.Wallet.Add(res, -hook.Wallet.Get(res));
        }
    }

    [Fact]
    public void Catalog_reads_the_war_chest_and_supply_market_from_base_economy()
    {
        var catalog = Hook.Catalog();
        Assert.NotNull(catalog.WarChest);
        Assert.NotNull(catalog.Supply);
        Assert.Contains(catalog.WarChest!.Rolls, r => r.Resource == SurvIds.ResFood && r.ScaleFrom == SurvIds.ResSoft);
        Assert.Equal(0.005, catalog.Supply!.Rate(SurvIds.ResStone));
        Assert.Equal(SurvIds.ResSoft, catalog.Supply.ScaleOf(SurvIds.ResFood));
        Assert.Equal(3, catalog.Supply.PackShares.Count);
    }

    [Fact]
    public void War_chest_is_a_saved_resource_id()
    {
        Assert.Contains(SurvIds.ResWarChest, SurvIds.Resources);
        Assert.Contains(SurvIds.ResWarChest, CampaignSession.SavedResources);
    }

    [Fact]
    public void A_won_battle_drops_a_war_chest_and_a_loss_drops_none()
    {
        var stage = CampaignCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, CampaignCatalog.FileName))).Stages[0];
        Assert.Equal(Resupply.PerBattleWin, BattleRewards.For(stage, true, true, 0).Resources[SurvIds.ResWarChest]);
        Assert.False(BattleRewards.For(stage, false, false, 0).Resources.ContainsKey(SurvIds.ResWarChest));
    }

    [Fact]
    public void A_roll_always_holds_something_sized_to_the_castle()
    {
        var scale = new Dictionary<string, int> { [SurvIds.ResSoft] = 10000, [SurvIds.ResStone] = 8000, [SurvIds.ResWood] = 6000 };
        var rng = new Random(1);
        for (var i = 0; i < 500; i++)
        {
            var got = Resupply.Roll(WarChestRules.Default, scale, rng);
            Assert.NotEmpty(got);
            foreach (var pair in got)
            {
                Assert.True(pair.Value >= WarChestRules.Default.Floor, pair.Key);
                Assert.True(pair.Value <= 10000 * 0.13, pair.Key + " " + pair.Value);
            }
        }
    }

    [Fact]
    public void Rolls_are_random()
    {
        var scale = new Dictionary<string, int> { [SurvIds.ResSoft] = 10000, [SurvIds.ResStone] = 8000, [SurvIds.ResWood] = 6000 };
        var rng = new Random(3);
        var seen = new HashSet<int>();
        for (var i = 0; i < 40; i++)
        {
            seen.Add(Resupply.Roll(WarChestRules.Default, scale, rng).GetValueOrDefault(SurvIds.ResSoft));
        }

        Assert.True(seen.Count > 5);
    }

    [Fact]
    public void Shortfall_lists_only_what_the_wallet_lacks()
    {
        var hook = NewHook();
        Empty(hook);
        hook.Wallet.Add(SurvIds.ResSoft, 5000);
        hook.Wallet.Add(SurvIds.ResStone, 1000);
        var cost = new Dictionary<string, int> { [SurvIds.ResSoft] = 2000, [SurvIds.ResStone] = 1500, [SurvIds.ResWood] = 1200 };
        var gap = hook.Resupply.Shortfall(cost);
        Assert.False(gap.ContainsKey(SurvIds.ResSoft));
        Assert.Equal(500, gap[SurvIds.ResStone]);
        Assert.Equal(1200, gap[SurvIds.ResWood]);
    }

    [Fact]
    public void Opening_for_a_cost_stops_once_it_is_covered_and_keeps_the_rest()
    {
        var hook = NewHook();
        Empty(hook);
        hook.Wallet.Add(SurvIds.ResWarChest, 200);
        var plot = hook.Base.Hq!;
        var opened = hook.Resupply.OpenFor(plot.UpgradeCost);
        Assert.NotEmpty(opened);
        Assert.Empty(hook.Resupply.ShortfallFor(plot.Id));
        Assert.Equal(200 - opened.Count, hook.Resupply.ChestCount);
        Assert.True(opened.Count < 200);

        // One fewer chest would not have covered it (it stopped as soon as it could).
        Assert.Empty(hook.Resupply.OpenFor(plot.UpgradeCost));
        Assert.Equal(200 - opened.Count, hook.Resupply.ChestCount);
        Assert.True(hook.Base.TryStartUpgrade(plot.Id));
    }

    [Fact]
    public void Opening_with_no_chests_does_nothing()
    {
        var hook = NewHook();
        Empty(hook);
        Assert.Null(hook.Resupply.OpenOne());
        Assert.Empty(hook.Resupply.OpenFor(hook.Base.Hq!.UpgradeCost));
        Assert.NotEmpty(hook.Resupply.ShortfallFor(hook.Base.Hq!.Id));
    }

    [Fact]
    public void Gap_offer_buys_exactly_what_is_missing_for_gems()
    {
        var hook = NewHook();
        Empty(hook);
        var plot = hook.Base.Hq!;
        var gap = hook.Resupply.GapOffer(hook.Resupply.ShortfallFor(plot.Id))!;
        Assert.Equal(SupplyOfferKinds.Gap, gap.Kind);
        Assert.Equal(plot.UpgradeCost.Count, gap.Grants.Count);

        // Castle Lv 1: 2,000 gold x 0.004 + 1,500 stone x 0.005 + 1,200 wood x 0.005 = 21.5 -> 22 gems.
        Assert.Equal(22, gap.Gems);
        Assert.False(hook.Resupply.TryBuy(gap));
        Assert.Equal(22, hook.Resupply.GemShortfall(gap));

        hook.Wallet.Add(SurvIds.ResHard, 30);
        Assert.True(hook.Resupply.TryBuy(gap));
        Assert.Equal(8, hook.Wallet.Get(SurvIds.ResHard));
        Assert.Equal(UpgradeBlock.None, hook.Base.CheckUpgrade(plot.Id));
    }

    [Fact]
    public void No_gap_offer_when_nothing_is_missing()
    {
        Assert.Null(NewHook().Resupply.GapOffer(new Dictionary<string, int>()));
    }

    [Fact]
    public void Packs_and_bundles_scale_with_the_castle_and_bigger_ones_are_cheaper_per_unit()
    {
        var hook = NewHook();
        var r = hook.Resupply;
        var stone = r.Packs(SurvIds.ResStone);
        Assert.Equal(3, stone.Count);
        Assert.Equal(150, stone[0].Grants[SurvIds.ResStone]);
        Assert.Equal(1500, stone[2].Grants[SurvIds.ResStone]);
        Assert.Equal(20, stone[2].SavePercent);
        for (var i = 1; i < stone.Count; i++)
        {
            var perUnitBefore = (double)stone[i - 1].Gems / stone[i - 1].Grants[SurvIds.ResStone];
            var perUnit = (double)stone[i].Gems / stone[i].Grants[SurvIds.ResStone];
            Assert.True(perUnit < perUnitBefore, $"tier {i}");
        }

        // Food has no Castle cost: its packs are sized from gold.
        Assert.Equal(2000, r.Packs(SurvIds.ResFood)[2].Grants[SurvIds.ResFood]);

        var bundles = r.Bundles();
        Assert.Equal(2, bundles.Count);
        Assert.Equal(hook.Base.Hq!.UpgradeCost.Keys.OrderBy(k => k), bundles[1].Grants.Keys.OrderBy(k => k));
        Assert.True(bundles[1].Gems < r.PriceOf(bundles[1].Grants));

        // Castle Lv 2: everything grows with it.
        var before = bundles[1].Grants[SurvIds.ResSoft];
        hook.Wallet.Grant(hook.Base.Hq!.UpgradeCost);
        Assert.True(hook.Base.TryStartUpgrade(hook.Base.Hq!.Id));
        hook.Wallet.Add(SurvIds.ResHard, 10_000);
        Assert.Equal(2, hook.Rush(hook.Base.Hq!.Id, out _));
        Assert.True(r.Bundles()[1].Grants[SurvIds.ResSoft] > before);
    }

    [Fact]
    public void Nice_rounds_to_shop_numbers()
    {
        Assert.Equal(150, Resupply.Nice(148));
        Assert.Equal(1200, Resupply.Nice(1234));
        Assert.Equal(48000, Resupply.Nice(47_600));
        Assert.Equal(1_300_000, Resupply.Nice(1_260_000));
    }
}
