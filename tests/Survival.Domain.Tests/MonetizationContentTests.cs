using Survival.Domain.Campaign;
using Survival.Domain.Clock;
using Survival.Domain.Economy;
using Survival.Domain.Ids;
using Survival.Domain.Store;

namespace Survival.Domain.Tests;

/// <summary>
/// Monetization content 1A+2A: weekly featured hero bundles, RowanCoat skin own/equip, live-event packs/schedule,
/// and catalog sync for the new SKUs.
/// </summary>
public sealed class MonetizationContentTests
{
    private static FeaturedHeroCatalog Featured() =>
        FeaturedHeroCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, FeaturedHeroCatalog.FileName)));

    private static SkinCatalog Skins() =>
        SkinCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, SkinCatalog.FileName)));

    private static LiveEventCatalog Events() =>
        LiveEventCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, LiveEventCatalog.FileName)));

    private static (CampaignSession Campaign, StoreSystem Store, SandboxPurchaseService Sandbox) Session()
    {
        var catalog = CampaignCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, CampaignCatalog.FileName)));
        var wallet = new Wallet();
        var campaign = new CampaignSession(catalog, wallet, new ManualClock(1_700_000_000));
        var sandbox = new SandboxPurchaseService();
        var store = new StoreSystem(Hook.Catalog().Stores, Hook.Products(), sandbox, wallet);
        return (campaign, store, sandbox);
    }

    [Fact]
    public void Weekly_featured_rotates_among_unowned_and_hides_when_all_owned()
    {
        var cat = Featured();
        Assert.Equal(5, cat.Heroes.Count);
        Assert.All(cat.Heroes, h => Assert.Equal(9.99, h.Usd));

        var owned = new[] { "hero.sir_aldric", "hero.lyra", "hero.rowan" };
        var a = cat.Featured(owned, weekIndex: 0);
        var b = cat.Featured(owned, weekIndex: 1);
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.NotEqual(a!.HeroId, b!.HeroId);
        Assert.Equal(cat.Heroes[0].HeroId, cat.Featured(owned, 0)!.HeroId);
        Assert.Equal(cat.Heroes[1].HeroId, cat.Featured(owned, 1)!.HeroId);
        Assert.Equal(cat.Heroes[0].HeroId, cat.Featured(owned, 5)!.HeroId); // wraps

        var all = cat.Heroes.Select(h => h.HeroId).Concat(owned).ToArray();
        Assert.Null(cat.Featured(all, 0));
    }

    [Fact]
    public void Featured_bundle_unlocks_hero_and_grants_shards_without_wallet_shard_keys()
    {
        var (campaign, store, _) = Session();
        var shop = new FeaturedHeroShop(Featured(), store, campaign);
        var def = shop.Catalog.Heroes[0];
        Assert.False(campaign.Roster.IsOwned(def.HeroId));

        PurchaseOutcome? got = null;
        shop.Buy(def.OfferId, o => got = o);
        Assert.True(got!.Ok);
        Assert.True(campaign.Roster.IsOwned(def.HeroId));
        Assert.Equal(def.Shards, campaign.Roster.Get(def.HeroId)!.Shards);
        Assert.Equal(0, campaign.Wallet.Get("shard:" + def.HeroId));
        Assert.True(campaign.HasBought(def.OfferId));

        PurchaseOutcome? again = null;
        shop.Buy(def.OfferId, o => again = o);
        Assert.False(again!.Ok);
    }

    [Fact]
    public void Skin_own_and_equip_gates_rowan_coat_default_off()
    {
        var (campaign, store, _) = Session();
        Assert.False(campaign.Skins.RowanCoatActive);
        Assert.Null(campaign.Skins.Equipped);

        var shop = new SkinShop(Skins(), store, campaign);
        var skin = Assert.Single(shop.Catalog.Skins);
        Assert.Equal(SurvIds.SkinRowanCoat, skin.Id);

        PurchaseOutcome? got = null;
        shop.Buy(skin.OfferId, o => got = o);
        Assert.True(got!.Ok);
        Assert.True(campaign.Skins.Owns(SurvIds.SkinRowanCoat));
        Assert.True(campaign.Skins.RowanCoatActive);

        campaign.Skins.Unequip();
        Assert.False(campaign.Skins.RowanCoatActive);
        Assert.True(campaign.Skins.Owns(SurvIds.SkinRowanCoat));
        Assert.True(campaign.Skins.Equip(SurvIds.SkinRowanCoat));

        var json = CampaignSave.Write(campaign);
        var (campaign2, _, _) = Session();
        Assert.True(CampaignSave.Read(campaign2, json));
        Assert.True(campaign2.Skins.Owns(SurvIds.SkinRowanCoat));
        Assert.True(campaign2.Skins.IsEquipped(SurvIds.SkinRowanCoat));
    }

    [Fact]
    public void Event_packs_grant_score_inside_schedule_and_score_stub_bumps_wallet()
    {
        var cat = Events();
        Assert.Equal(3, cat.Events.Count);
        Assert.Contains(cat.Events, e => e.TypeId == SurvIds.EventTypeSiege);
        Assert.All(cat.Events, e => Assert.Equal(4.99, e.Usd));

        var mid = new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(3, cat.Active(mid).Count);
        Assert.Empty(cat.Active(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        var (campaign, store, _) = Session();
        var shop = new EventPackShop(cat, store, campaign);
        var siege = cat.Find(SurvIds.EventTypeSiege)!;
        Assert.Equal(10, shop.AddScore(siege.TypeId));
        Assert.Equal(10, campaign.Wallet.Get(SurvIds.ResEventScore));

        PurchaseOutcome? got = null;
        shop.Buy(siege.OfferId, mid, o => got = o);
        Assert.True(got!.Ok);
        Assert.Equal(510, campaign.Wallet.Get(SurvIds.ResEventScore));
        Assert.Equal(80, campaign.Wallet.Get(SurvIds.ResHard));

        PurchaseOutcome? closed = null;
        shop.Buy(siege.OfferId, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), o => closed = o);
        Assert.False(closed!.Ok);
        Assert.Equal("store.event_closed", closed.Error);
    }

    [Fact]
    public void New_skus_are_synced_across_products_iap_rewards_and_stores()
    {
        var rewards = IapRewardCatalogTests.Rewards();
        var products = Hook.Products();
        foreach (var sku in new[]
                 {
                     SurvIds.SkuHeroBundleOakenshield, SurvIds.SkuSkinRowanCoat, SurvIds.SkuEventSiegePack,
                     SurvIds.SkuEventGuildCrusadePack, SurvIds.SkuEventBannerPack
                 })
        {
            Assert.True(products.ContainsKey(sku), sku);
            Assert.NotNull(rewards.Find(sku));
        }

        foreach (var offerId in SurvIds.FeaturedHeroOffers.Concat(SurvIds.SkinOffers).Concat(SurvIds.EventPackOffers))
        {
            var offer = Hook.Catalog().Stores.SelectMany(s => s.Offers).Single(o => o.Id == offerId);
            var r = rewards.Find(offer.Sku!)!;
            Assert.Equal(offer.Grants.OrderBy(kv => kv.Key), r.Grants.OrderBy(kv => kv.Key));
        }
    }
}
