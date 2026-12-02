using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Survival.Domain.Campaign;
using Survival.Domain.Clock;
using Survival.Domain.CloudSave;
using Survival.Domain.Economy;
using Survival.Domain.Ids;
using Survival.Domain.Iap;
using Survival.Domain.Kids;
using Survival.Domain.Runner;
using Survival.Domain.Store;

namespace Survival.Domain.Tests;

public sealed class RunnerDefeatOfferTests
{
    private static (PowerPackShop Shop, CampaignSession Campaign, SandboxPurchaseService Sandbox, ManualClock Clock) CreateShop(double now = 10_000)
    {
        var catalog = CampaignCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, CampaignCatalog.FileName)));
        var packs = PowerPackCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, PowerPackCatalog.FileName)));
        var clock = new ManualClock(now);
        var wallet = new Wallet();
        var campaign = new CampaignSession(catalog, wallet, clock);
        var sandbox = new SandboxPurchaseService();
        var store = new StoreSystem(Hook.Catalog().Stores, Hook.Products(), sandbox, wallet);
        return (new PowerPackShop(packs, store, campaign), campaign, sandbox, clock);
    }

    private static ChildSafetyPolicy Policy(bool child) =>
        KidsFiles.FamiliesPolicy(KidsFiles.Shipped(), child ? "under13" : "13plus");

    [Fact]
    public void Shortfall_pct_matches_power_gap_and_picks_right_sized_pack()
    {
        var runner = Runner.Catalog();
        var reqPowers = RunnerRequiredPower.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, RunnerRequiredPower.FileName)));
        var (shop, campaign, _, _) = CreateShop();
        var l31 = runner.ByNumber(31);
        var req31 = reqPowers.ForLevel(31);
        var result = new RunnerResult(l31.Id, false, 10, 4, 2, 6, 0, 200f, 35f, 31, l31.Length, l31.Length, false, false, 0f);

        // 18% short with no War Banner active -> $0.99 / $1.99 banner pack (at 18% short, needMul=1/0.82=1.22 -> $1.99 T2; at 15% short -> $0.99 T1).
        var lo82 = RunnerBalance.Uniform(runner, Math.Sqrt(req31 * 0.82));
        var plan82 = RunnerDefeatOffer.Plan(runner, l31, result, lo82, reqPowers, shop, Policy(child: false), bannerActiveOverride: false);
        Assert.Equal(18, plan82.ShortfallPct);
        Assert.False(plan82.BannerActive);
        Assert.Equal(SurvIds.OfferPowerT2, plan82.Offer!.Offer.Id);

        var lo85 = RunnerBalance.Uniform(runner, Math.Sqrt(req31 * 0.85));
        var plan85 = RunnerDefeatOffer.Plan(runner, l31, result, lo85, reqPowers, shop, Policy(child: false), bannerActiveOverride: false);
        Assert.Equal(15, plan85.ShortfallPct);
        Assert.Equal(SurvIds.OfferPowerT1, plan85.Offer!.Offer.Id);

        // Medium gap (~30% short) -> $4.99 Knight's Satchel when no Breakthrough active.
        var lo70 = RunnerBalance.Uniform(runner, Math.Sqrt(req31 * 0.70));
        var plan70 = RunnerDefeatOffer.Plan(runner, l31, result, lo70, reqPowers, shop, Policy(child: false), bannerActiveOverride: false);
        Assert.Equal(30, plan70.ShortfallPct);
        Assert.Equal(SurvIds.OfferPowerT3, plan70.Offer!.Offer.Id);

        // Large gap (~58% short, needMul ~2.38, effectiveGap ~1.97) -> $19.99 Warlord's Hoard.
        var lo42 = RunnerBalance.Uniform(runner, Math.Sqrt(req31 * 0.42));
        var plan42 = RunnerDefeatOffer.Plan(runner, l31, result, lo42, reqPowers, shop, Policy(child: false), bannerActiveOverride: false);
        Assert.Equal(58, plan42.ShortfallPct);
        Assert.Equal(SurvIds.OfferPowerT5, plan42.Offer!.Offer.Id);

        // Huge gap (~70% short, needMul ~3.33, effectiveGap ~2.75) -> $39.99 King's Treasury.
        var lo30 = RunnerBalance.Uniform(runner, Math.Sqrt(req31 * 0.30));
        var plan30 = RunnerDefeatOffer.Plan(runner, l31, result, lo30, reqPowers, shop, Policy(child: false), bannerActiveOverride: false);
        Assert.Equal(SurvIds.OfferPowerT6, plan30.Offer!.Offer.Id);

        // War Banner already active with 15% remaining gap -> recommends Tome pack (Starter while unbought, else T3).
        var planBanner = RunnerDefeatOffer.Plan(runner, l31, result, lo85, reqPowers, shop, Policy(child: false), bannerActiveOverride: true);
        Assert.True(planBanner.BannerActive);
        Assert.Equal(SurvIds.OfferPowerStarter, planBanner.Offer!.Offer.Id);

        PurchaseOutcome? starterOut = null;
        shop.Buy(SurvIds.OfferPowerStarter, o => starterOut = o);
        Assert.True(starterOut?.Ok);
        var planBannerNoStarter = RunnerDefeatOffer.Plan(runner, l31, result, lo85, reqPowers, shop, Policy(child: false), bannerActiveOverride: true);
        Assert.Equal(SurvIds.OfferPowerT3, planBannerNoStarter.Offer!.Offer.Id);

        // At or above required power -> ShortfallPct is 0.
        var lo105 = RunnerBalance.Uniform(runner, Math.Sqrt(req31 * 1.05));
        var planOk = RunnerDefeatOffer.Plan(runner, l31, result, lo105, reqPowers, shop, Policy(child: false), bannerActiveOverride: false);
        Assert.Equal(0, planOk.ShortfallPct);
        Assert.Equal(SurvIds.OfferPowerT1, planOk.Offer!.Offer.Id);
    }

    [Fact]
    public void Breakthrough_pack_triggers_once_on_first_L31_loss_lasts_48h_and_survives_save()
    {
        var (shop, campaign, _, clock) = CreateShop(now: 50_000);
        var runner = Runner.Catalog();
        var reqPowers = RunnerRequiredPower.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, RunnerRequiredPower.FileName)));
        var l31 = runner.ByNumber(31);
        var result31 = new RunnerResult(l31.Id, false, 10, 4, 2, 6, 0, 200f, 35f, 31, l31.Length, l31.Length, false, false, 0f);

        // Before first loss at L31: hidden and cannot buy.
        Assert.DoesNotContain(shop.Available(), r => r.Offer.Id == SurvIds.OfferPowerBreakthrough);
        PurchaseOutcome? got = null;
        shop.Buy(SurvIds.OfferPowerBreakthrough, o => got = o);
        Assert.False(got?.Ok);
        Assert.Equal("store.offer_expired", got?.Error);

        // Losing at L30 or L32 does not trigger L31 Breakthrough.
        Assert.False(shop.NoteRunnerLoss(30));
        Assert.False(shop.NoteRunnerLoss(32));
        Assert.Equal(0, campaign.BreakthroughUntil);

        // First loss at L31 starts exact 48h window.
        Assert.True(shop.NoteRunnerLoss(31));
        Assert.Equal(50_000 + (48 * 3600), campaign.BreakthroughUntil);
        Assert.Contains(shop.Available(), r => r.Offer.Id == SurvIds.OfferPowerBreakthrough);

        var plan = RunnerDefeatOffer.Plan(runner, l31, result31, RunnerLoadout.None, reqPowers, shop, Policy(child: false));
        Assert.True(plan.IsBreakthrough);
        Assert.Equal(SurvIds.OfferPowerBreakthrough, plan.Offer!.Offer.Id);
        Assert.Equal(48 * 3600, plan.CountdownSeconds, 1);

        // Second loss 10h later never resets the 48h timer.
        clock.Advance(10 * 3600);
        Assert.False(shop.NoteRunnerLoss(31));
        Assert.Equal(50_000 + (48 * 3600), campaign.BreakthroughUntil);
        Assert.Equal(38 * 3600, shop.RemainingSeconds(plan.Offer.Pack), 1);

        // Persists across CampaignSave write/load (and missing field in old saves stays 0).
        var json = campaign.Save();
        var reloaded = new CampaignSession(campaign.Catalog, new Wallet(), new ManualClock(clock.Now));
        Assert.True(reloaded.Load(json));
        Assert.Equal(campaign.BreakthroughUntil, reloaded.BreakthroughUntil);
        Assert.True(reloaded.IsBreakthroughActive(clock.Now));

        var oldSave = new CampaignSession(campaign.Catalog, new Wallet(), new ManualClock(clock.Now));
        Assert.True(oldSave.Load(json.Replace("\"breakthrough_until\"", "\"x_bt\"")));
        Assert.Equal(0, oldSave.BreakthroughUntil);
        Assert.False(oldSave.IsBreakthroughActive(clock.Now));

        // Buying marks one-time bought and removes from Available.
        got = null;
        shop.Buy(SurvIds.OfferPowerBreakthrough, o => got = o);
        Assert.True(got?.Ok);
        Assert.True(campaign.HasBought(SurvIds.OfferPowerBreakthrough));
        Assert.DoesNotContain(shop.Available(), r => r.Offer.Id == SurvIds.OfferPowerBreakthrough);
        Assert.False(campaign.IsBreakthroughActive(clock.Now));

        got = null;
        shop.Buy(SurvIds.OfferPowerBreakthrough, o => got = o);
        Assert.False(got?.Ok);
        Assert.Equal("store.already_bought", got?.Error);

        // Separate session checking 48h expiry without purchase.
        var (shopExp, campExp, _, clockExp) = CreateShop(now: 1_000);
        Assert.True(shopExp.NoteRunnerLoss(31));
        clockExp.Advance((48 * 3600) + 1);
        Assert.False(campExp.IsBreakthroughActive(clockExp.Now));
        Assert.DoesNotContain(shopExp.Available(), r => r.Offer.Id == SurvIds.OfferPowerBreakthrough);
        PurchaseOutcome? expOut = null;
        shopExp.Buy(SurvIds.OfferPowerBreakthrough, o => expOut = o);
        Assert.False(expOut?.Ok);
        Assert.Equal("store.offer_expired", expOut?.Error);
        Assert.False(shopExp.NoteRunnerLoss(31)); // one-time window never re-triggers after expiry
    }

    [Fact]
    public void Near_miss_detects_boss_fight_near_boss_and_near_finish_and_ignores_early_deaths()
    {
        var runner = Runner.Catalog();
        var bossLevel = runner.ByNumber(30); // boss every 5th level
        Assert.True(bossLevel.HasBoss);

        // Real RunnerRun with too-weak squad on boss level reaching boss or late road populates telemetry.
        var run = new RunnerRun(runner, bossLevel, RunnerLoadout.None);
        while (!run.Over && run.Seconds < 120f)
        {
            run.Step(1f / 30f);
        }

        Assert.True(run.Over);
        Assert.Equal(bossLevel.HasBoss, run.Result.HasBoss);
        Assert.Equal(run.ArenaLine, run.Result.ArenaLine);
        Assert.Equal(run.Finish, run.Result.Finish);

        var bossEngagedLoss = new RunnerResult(bossLevel.Id, false, 20, 5, 1, 6, 0, 290f, 40f, 30, 330f, 300f, true, true, 0.14f);
        var nmBoss = RunnerDefeatOffer.EvaluateNearMiss(bossEngagedLoss);
        Assert.True(nmBoss.IsNearMiss);
        Assert.Equal(RunnerNearMissKind.BossFight, nmBoss.Kind);
        Assert.Equal(14, nmBoss.BossHpLeftPct);

        var nearBossLoss = new RunnerResult(bossLevel.Id, false, 15, 4, 1, 5, 0, 260f, 35f, 30, 330f, 300f, true, false, 1f);
        var nmNearBoss = RunnerDefeatOffer.EvaluateNearMiss(nearBossLoss);
        Assert.Equal(RunnerNearMissKind.NearBoss, nmNearBoss.Kind);
        Assert.Equal(40, nmNearBoss.MetresToGoal);
        Assert.Equal(86, nmNearBoss.ProgressPct);

        var nearFinishLoss = new RunnerResult("l31", false, 18, 5, 1, 6, 0, 280f, 38f, 31, 330f, 330f, false, false, 0f);
        var nmFinish = RunnerDefeatOffer.EvaluateNearMiss(nearFinishLoss);
        Assert.Equal(RunnerNearMissKind.NearFinish, nmFinish.Kind);
        Assert.Equal(50, nmFinish.MetresToGoal);
        Assert.Equal(84, nmFinish.ProgressPct);

        var earlyLoss = new RunnerResult("l31", false, 4, 1, 1, 2, 0, 100f, 15f, 31, 330f, 330f, false, false, 0f);
        Assert.False(RunnerDefeatOffer.EvaluateNearMiss(earlyLoss).IsNearMiss);

        var won = new RunnerResult("l31", true, 30, 8, 0, 10, 8, 330f, 42f, 31, 330f, 330f, false, false, 0f);
        Assert.False(RunnerDefeatOffer.EvaluateNearMiss(won).IsNearMiss);
    }

    [Fact]
    public void Losses_remain_strictly_free_and_child_mode_hides_prompted_offers_and_countdowns()
    {
        var (shop, campaign, _, clock) = CreateShop(now: 5_000);
        var runner = Runner.Catalog();
        var reqPowers = RunnerRequiredPower.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, RunnerRequiredPower.FileName)));
        var l31 = runner.ByNumber(31);
        campaign.UnlockRunner(31);

        // Trigger Breakthrough on first L31 loss and buy it (+3 War Banners).
        Assert.True(shop.NoteRunnerLoss(31));
        PurchaseOutcome? got = null;
        shop.Buy(SurvIds.OfferPowerBreakthrough, o => got = o);
        Assert.True(got?.Ok);
        Assert.Equal(3, campaign.Wallet.Get(SurvIds.ResRunnerBoost));

        // Near-miss loss on L31: zero War Banners spent, zero rewards, free retry allowed.
        var nearLoss = new RunnerResult(l31.Id, false, 20, 6, 0, 8, 0, 295f, 40f, 31, l31.Length, l31.Length, false, false, 0f);
        var lossBundle = RunnerRewards.For(l31, nearLoss);
        RunnerRewards.Grant(lossBundle, campaign);
        Assert.Empty(lossBundle.Resources);
        Assert.Equal(3, campaign.Wallet.Get(SurvIds.ResRunnerBoost));
        Assert.Equal(31, campaign.RunnerUnlocked);
        Assert.True(RunnerProgress.CanRetry(campaign.RunnerUnlocked, 31, nearLoss.Won, runner.Levels.Count));

        // RunnerHandoff tracks banked losses (0 banner spend) vs banked wins (1 spend per unbeaten clear).
        RunnerHandoff.Reset();
        RunnerHandoff.Begin(l31.Id, 31, campaign, shop, () => { });
        RunnerHandoff.Bank(nearLoss, lossBundle);
        Assert.Equal(0, RunnerHandoff.PendingBannerSpends);
        Assert.True(RunnerBanner.Active(campaign, RunnerHandoff.PendingBannerSpends));
        var win31 = new RunnerResult(l31.Id, true, 30, 8, 0, 10, 8, l31.Length, 44f, 31, l31.Length, l31.Length, false, false, 0f);
        RunnerHandoff.Bank(win31, RunnerRewards.For(l31, win31));
        Assert.Equal(1, RunnerHandoff.PendingBannerSpends);
        RunnerHandoff.Reset();

        // Winning consumes 1 War Banner.
        RunnerRewards.Grant(RunnerRewards.For(l31, win31), campaign);
        Assert.Equal(2, campaign.Wallet.Get(SurvIds.ResRunnerBoost));
        Assert.Equal(32, campaign.RunnerUnlocked);

        // Child mode hides prompted defeat SKU offers, sales tags, and countdowns while keeping near-miss + gap insight.
        var (childShop, _, _, _) = CreateShop(now: clock.Now);
        childShop.NoteRunnerLoss(31);
        var childPlan = RunnerDefeatOffer.Plan(runner, l31, nearLoss, RunnerLoadout.None, reqPowers, childShop, Policy(child: true));
        Assert.True(childPlan.NearMiss.IsNearMiss);
        Assert.True(childPlan.ShortfallPct > 0);
        Assert.Null(childPlan.Offer);
        Assert.False(childPlan.IsBreakthrough);
        Assert.Equal(0, childPlan.CountdownSeconds);
        Assert.False(childPlan.ShowSalesTag);
    }

    [Fact]
    public void Cloud_save_merge_and_entitlement_inbox_preserve_breakthrough_state()
    {
        var (shop, campaign, _, clock) = CreateShop(now: 1000);
        var inbox = new EntitlementInbox();
        inbox.Note(new PurchaseOutcome(
            true,
            "com.brightmoatstudios.kingdomdefense.power_breakthrough",
            "rcpt",
            null,
            null,
            null,
            Verified: true));
        inbox.Apply(campaign, null);
        Assert.True(campaign.HasBought(SurvIds.OfferPowerBreakthrough));

        var docA = new CloudSaveDocument { SavedAt = 10, CampaignJson = "{\"version\":1,\"wallet\":{},\"heroes\":{},\"cleared\":[],\"wins\":0,\"battles\":0,\"bounty\":0,\"runner_unlocked\":31,\"bought_once\":[],\"breakthrough_until\":180000}" };
        var docB = new CloudSaveDocument { SavedAt = 20, CampaignJson = "{\"version\":1,\"wallet\":{},\"heroes\":{},\"cleared\":[],\"wins\":0,\"battles\":0,\"bounty\":0,\"runner_unlocked\":31,\"bought_once\":[\"offer.power_breakthrough\"],\"breakthrough_until\":200000}" };
        var merged = CloudSaveMerge.Merge(docA, docB);
        var mergedCampaign = new CampaignSession(campaign.Catalog, new Wallet(), new ManualClock(clock.Now));
        Assert.True(mergedCampaign.Load(merged.CampaignJson!));
        Assert.Equal(180000, mergedCampaign.BreakthroughUntil);
        Assert.True(mergedCampaign.HasBought(SurvIds.OfferPowerBreakthrough));
    }
}
