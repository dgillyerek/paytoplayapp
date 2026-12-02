using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Survival.Domain.Base;
using Survival.Domain.Campaign;
using Survival.Domain.Clock;
using Survival.Domain.CloudSave;
using Survival.Domain.Crusade;
using Survival.Domain.Economy;
using Survival.Domain.Iap;
using Survival.Domain.Ids;
using Survival.Domain.Session;
using Survival.Domain.Store;
using Survival.Domain.Subscription;
using Survival.Domain.Taps;
using Survival.Domain.View;
using Xunit;

namespace Survival.Domain.Tests;

public sealed class RecurringRevenueTests
{
    private static (HookSession Hook, ManualClock Clock, SandboxPurchaseService Pay) RichHook(double now = 1_800_000_000)
    {
        var clock = new ManualClock(now);
        var pay = new SandboxPurchaseService();
        var wallet = new Wallet();
        var hook = new HookSession(Hook.Catalog(), wallet, clock, Hook.Products(), pay);
        wallet.Grant(new Dictionary<string, int>
        {
            [SurvIds.ResSoft] = 1_000_000,
            [SurvIds.ResFood] = 1_000_000,
            [SurvIds.ResWood] = 1_000_000,
            [SurvIds.ResStone] = 1_000_000,
        });
        return (hook, clock, pay);
    }

    // ---------- Permanent Second Builder ($4.99 one-time) ----------

    [Fact]
    public void Permanent_second_builder_is_4_99_one_time_and_permanently_adds_a_build_slot()
    {
        var (hook, clock, pay) = RichHook();
        hook.Base.RestoreLevel(SurvIds.BasePlotHq01, 2);
        Assert.Equal(1, hook.Timers.Slots);
        Assert.False(hook.HasPermanentBuilder);
        Assert.True(hook.PermanentBuilderOffered);
        Assert.Equal("$4.99", hook.PermanentBuilderProduct!.PriceLabel);

        Assert.True(hook.Base.TryStartUpgrade(SurvIds.BasePlotHq01));
        Assert.Equal(UpgradeBlock.QueueBusy, hook.Base.CheckUpgrade(SurvIds.BasePlotFarm01));
        Assert.True(hook.AnyBuilderOffered(SurvIds.BasePlotFarm01));

        var ok = false;
        hook.BuyPermanentBuilderAndUpgrade(SurvIds.BasePlotFarm01, r => ok = r);
        Assert.True(ok);
        Assert.True(hook.HasPermanentBuilder);
        Assert.False(hook.PermanentBuilderOffered);
        Assert.Equal(2, hook.Timers.Slots);
        Assert.True(hook.Base.IsUpgrading(SurvIds.BasePlotFarm01));
        Assert.Single(pay.History);

        // Cannot be purchased a second time.
        PurchaseOutcome? second = null;
        hook.BuyPermanentBuilder(o => second = o);
        Assert.False(second!.Ok);
        Assert.Equal("store.already_bought", second.Error);
        Assert.Single(pay.History);

        // Stays active forever (even 100 days later), and temp builder can still add a 3rd slot when both are busy.
        clock.Advance(100 * 86400);
        Assert.Equal(2, hook.Timers.Slots);
        hook.HireTempBuilder(o => Assert.True(o.Ok));
        Assert.Equal(3, hook.Timers.Slots);
    }

    [Fact]
    public void Permanent_second_builder_survives_village_save_cloud_merge_and_unsolicited_restore()
    {
        var (hook, clock, _) = RichHook();
        hook.BuyPermanentBuilder(o => Assert.True(o.Ok));
        var saved = VillageSave.Capture(hook.Base, hook.Build);

        var fresh = new HookSession(Hook.Catalog(), new Wallet(), clock, Hook.Products(), new SandboxPurchaseService());
        Assert.False(fresh.HasPermanentBuilder);
        Assert.True(VillageSave.Apply(saved, fresh.Base, fresh.Build));
        Assert.True(fresh.HasPermanentBuilder);
        Assert.Equal(2, fresh.Timers.Slots);

        // Cloud save merge preserves permanent_builder even if the incoming save lacks it.
        var emptyVillage = VillageSave.Capture(new HookSession(Hook.Catalog(), new Wallet(), clock, Hook.Products(), new SandboxPurchaseService()).Base, fresh.Build);
        var merged = CloudSaveMerge.Merge(
            new CloudSaveDocument { VillageJson = saved },
            new CloudSaveDocument { VillageJson = emptyVillage });
        var restored = new HookSession(Hook.Catalog(), new Wallet(), clock, Hook.Products(), new SandboxPurchaseService());
        Assert.True(VillageSave.Apply(merged.VillageJson, restored.Base, restored.Build));
        Assert.True(restored.HasPermanentBuilder);

        // Unsolicited verified server purchase restores permanent_builder.
        var liveHook = new HookSession(Hook.Catalog(), new Wallet(), clock, Hook.Products(), new SandboxPurchaseService());
        Assert.True(liveHook.ApplyUnsolicitedPurchase(new PurchaseOutcome(
            true,
            liveHook.PermanentBuilderProduct!.ProductId,
            "tok",
            null,
            PurchaseOutcome.NoGrants,
            new[] { EntitlementInbox.PermanentBuilder },
            Verified: true)));
        Assert.True(liveHook.HasPermanentBuilder);
    }

    // ---------- Royal Charter Monthly Subscription ----------

    [Fact]
    public void Royal_charter_grants_daily_gems_once_per_day_while_active()
    {
        var clock = new ManualClock(1_800_000_000);
        var wallet = new Wallet();
        var charter = new RoyalCharter(clock);

        Assert.False(charter.IsActive);
        Assert.False(charter.CanClaimDaily);
        Assert.Null(charter.ClaimDaily(wallet));

        charter.Activate();
        Assert.True(charter.IsActive);
        Assert.Equal(30, charter.DaysLeft);
        Assert.True(charter.CanClaimDaily);

        var day1 = charter.ClaimDaily(wallet);
        Assert.NotNull(day1);
        Assert.Equal(RoyalCharter.DailyGems, day1![SurvIds.ResHard]);
        Assert.Equal(RoyalCharter.DailyGems, wallet.Get(SurvIds.ResHard));
        Assert.False(charter.CanClaimDaily);
        Assert.Null(charter.ClaimDaily(wallet));

        // Next calendar day opens a fresh claim.
        clock.Advance(86400);
        Assert.True(charter.CanClaimDaily);
        Assert.NotNull(charter.ClaimDaily(wallet));
        Assert.Equal(RoyalCharter.DailyGems * 2, wallet.Get(SurvIds.ResHard));
        Assert.Equal(2, charter.TotalClaims);

        // After 30 days, subscription expires and daily claims stop.
        clock.Advance(30 * 86400);
        Assert.False(charter.IsActive);
        Assert.False(charter.CanClaimDaily);
        Assert.Null(charter.ClaimDaily(wallet));
    }

    [Fact]
    public void Royal_charter_grants_second_builder_and_self_collecting_farms_while_subscribed()
    {
        var (hook, clock, _) = RichHook(1_800_000_000);
        var charter = new RoyalCharter(clock);

        // Before subscribing: 1 builder, farms do NOT auto-collect.
        hook.SyncRoyalCharter(charter);
        Assert.Equal(1, hook.Timers.Slots);
        Assert.False(hook.Base.AutoCollectFarms);
        var foodBefore = hook.Wallet.Get(SurvIds.ResFood);
        var woodBefore = hook.Wallet.Get(SurvIds.ResWood);
        clock.Advance(120);
        hook.Tick();
        Assert.Equal(foodBefore, hook.Wallet.Get(SurvIds.ResFood));
        Assert.Equal(woodBefore, hook.Wallet.Get(SurvIds.ResWood));

        // Subscribe: 2 builders + farms collect themselves automatically on Tick.
        charter.Activate();
        hook.SyncRoyalCharter(charter);
        Assert.Equal(2, hook.Timers.Slots);
        Assert.True(hook.Base.AutoCollectFarms);

        var autoEvents = 0;
        hook.Base.AutoCollected += (_, res, amt) =>
        {
            Assert.Equal(SurvIds.ResFood, res);
            Assert.True(amt > 0);
            autoEvents++;
        };

        clock.Advance(60);
        hook.Tick();
        Assert.True(autoEvents >= 2, "both starting farms should auto-collect");
        Assert.True(hook.Wallet.Get(SurvIds.ResFood) > foodBefore);
        // Lumber mills remain manual (only farms auto-collect).
        Assert.Equal(woodBefore, hook.Wallet.Get(SurvIds.ResWood));

        // Start two concurrent upgrades using the Charter's second builder.
        hook.Base.RestoreLevel(SurvIds.BasePlotHq01, 2);
        Assert.True(hook.Base.TryStartUpgrade(SurvIds.BasePlotHq01));
        Assert.True(hook.Base.TryStartUpgrade(SurvIds.BasePlotFarm01));

        // When subscription expires: back to 1 builder and farms stop auto-collecting.
        clock.Advance(RoyalCharter.PeriodSeconds + 1);
        hook.SyncRoyalCharter(charter);
        Assert.Equal(1, hook.Timers.Slots);
        Assert.False(hook.Base.AutoCollectFarms);
    }

    [Fact]
    public void Royal_charter_persists_integrates_with_entitlement_inbox_and_rail_actionable()
    {
        var clock = new ManualClock(1_800_000_000);
        var charter = new RoyalCharter(clock);
        var wallet = new Wallet();

        Assert.True(RailActionable.RoyalCharter(charter)); // available to subscribe

        var serverExpiry = clock.Now + (20 * 86400);
        var inbox = new EntitlementInbox();
        inbox.Note(new PurchaseOutcome(
            true,
            RoyalCharter.FallbackProductId,
            "tok-sub",
            null,
            PurchaseOutcome.NoGrants,
            new[] { EntitlementInbox.RoyalCharter },
            Verified: true,
            ExpiresAt: serverExpiry));
        inbox.Apply(null, null, charter);

        Assert.True(charter.IsActive);
        Assert.Equal(serverExpiry, charter.ExpiresAt, 3);
        Assert.True(RailActionable.RoyalCharter(charter)); // daily gems ready

        Assert.NotNull(charter.ClaimDaily(wallet));
        Assert.False(RailActionable.RoyalCharter(charter)); // active + claimed today -> rail hides until tomorrow

        var json = charter.Save();
        var reloaded = new RoyalCharter(clock);
        Assert.True(reloaded.Load(json));
        Assert.Equal(charter.ExpiresAt, reloaded.ExpiresAt, 3);
        Assert.Equal(charter.LastClaimDay, reloaded.LastClaimDay);
        Assert.Equal(charter.TotalClaims, reloaded.TotalClaims);
        Assert.False(reloaded.CanClaimDaily);
    }

    [Fact]
    public void Crusade_banner_price_in_products_json_is_below_9_99()
    {
        var pass = Hook.Products()[SurvIds.SkuPassSeason];
        Assert.StartsWith("$", pass.PriceLabel);
        var usd = decimal.Parse(pass.PriceLabel.TrimStart('$'), System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(usd < 9.99m, $"Crusade Banner price {pass.PriceLabel} should be below $9.99");
    }

    [Fact]
    public void Permanent_builder_keeps_two_slots_after_royal_charter_expires()
    {
        var (hook, clock, _) = RichHook();
        hook.BuyPermanentBuilder(o => Assert.True(o.Ok));
        Assert.Equal(2, hook.Timers.Slots);

        var charter = new RoyalCharter(clock);
        charter.Activate();
        hook.SyncRoyalCharter(charter);
        Assert.Equal(2, hook.Timers.Slots); // permanent + charter share the same 2nd slot
        Assert.True(hook.Base.AutoCollectFarms);

        clock.Advance(RoyalCharter.PeriodSeconds + 1);
        hook.SyncRoyalCharter(charter);
        Assert.False(charter.IsActive);
        Assert.False(hook.Base.AutoCollectFarms);
        Assert.True(hook.HasPermanentBuilder);
        Assert.Equal(2, hook.Timers.Slots); // permanent second builder survives expiry
    }

    [Fact]
    public void Kingdom_path_and_crusade_banner_summarize_passed_on_premium_rewards()
    {
        var campaignCatalog = CampaignCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, CampaignCatalog.FileName)));
        var wallet = new Wallet();
        var campaign = new CampaignSession(campaignCatalog, wallet, new ManualClock(1000));
        var store = new StoreSystem(Hook.Catalog().Stores, Hook.Products(), new SandboxPurchaseService(), wallet);
        var trackCatalog = RewardTrackCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, RewardTrackCatalog.FileName)));
        var track = new RewardTrack(trackCatalog, store, campaign);

        campaign.UnlockRunner(14);
        Assert.True(track.LockedReachedCountForPass(TrackTier.Royal) > 0);
        Assert.True(track.LockedReachedGemsForPass(TrackTier.Royal) > 0);
        Assert.Contains(SurvIds.ResHard, track.LockedReachedRewardsForPass(TrackTier.Royal).Keys);

        var midSeason = CrusadeBanner.SeasonEpoch + (10 * CrusadeBanner.SeasonSeconds) + 3600;
        var banner = new CrusadeBanner(new ManualClock(midSeason));
        banner.AddXp(CrusadeXpSource.RunnerLevel, 21);
        Assert.True(banner.LockedReachedCount > 0);
        Assert.True(banner.LockedReachedGems > 0);
        Assert.Contains(SurvIds.ResHard, banner.LockedReachedRewards().Keys);

        banner.UnlockPremium();
        Assert.Equal(0, banner.LockedReachedCount);
        Assert.Equal(0, banner.LockedReachedGems);
    }

    [Fact]
    public void Crusade_banner_end_of_season_gem_tier_skip_opens_in_final_week()
    {
        var midSeason = CrusadeBanner.SeasonEpoch + (10 * CrusadeBanner.SeasonSeconds) + 3600;
        var clock = new ManualClock(midSeason);
        var banner = new CrusadeBanner(clock);
        var wallet = new Wallet();
        wallet.Add(SurvIds.ResHard, 10_000);
        banner.AddXp(CrusadeXpSource.RunnerLevel, 3);

        Assert.False(banner.CanSkipTier);
        Assert.False(banner.TrySkipTier(wallet, 1));

        clock.Advance(banner.SecondsLeft - CrusadeBanner.TierSkipWindowSeconds + 60);
        Assert.True(banner.CanSkipTier);
        var before = banner.TierReached;
        Assert.True(banner.TrySkipTier(wallet, 1));
        Assert.Equal(before + 1, banner.TierReached);
    }

    [Fact]
    public void Merchant_ships_five_rotating_1_99_bundles_matching_iap_rewards()
    {
        var products = Hook.Products();
        var skus = new[]
        {
            SurvIds.SkuMerchantBundle,
            SurvIds.SkuMerchantMason,
            SurvIds.SkuMerchantTimber,
            SurvIds.SkuMerchantHarvest,
            SurvIds.SkuMerchantClockmaker,
        };
        Assert.All(skus, sku =>
        {
            Assert.True(products.ContainsKey(sku), sku);
            Assert.Equal("$1.99", products[sku].PriceLabel);
        });

        var rewards = IapRewardCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.PackDir, "store", IapRewardCatalog.FileName)));
        Assert.All(skus, sku =>
        {
            var row = rewards.Find(sku);
            Assert.NotNull(row);
            Assert.Equal(IapProductType.Consumable, row!.Type);
        });

        var cfg = MerchantConfig.Default;
        var paid = cfg.Deals.Where(d => d.Kind == MerchantDealKinds.Sku).Select(d => d.Id).ToHashSet();
        Assert.Contains("bundle_caravan", paid);
        Assert.Contains("bundle_mason", paid);
        Assert.Contains("bundle_timber", paid);
        Assert.Contains("bundle_harvest", paid);
        Assert.Contains("bundle_clockmaker", paid);
        Assert.Equal(5, paid.Count);
    }
}
