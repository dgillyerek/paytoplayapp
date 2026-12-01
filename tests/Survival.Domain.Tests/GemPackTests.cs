using Survival.Domain.Ids;
using Survival.Domain.Store;

namespace Survival.Domain.Tests;

public sealed class GemPackTests
{
    [Fact]
    public void Ladder_covers_Stormcrest_and_Emberfang_with_bonus_tiers()
    {
        var shop = Hook.Catalog().Stores.Single(s => s.Id == SurvIds.StoreGemShop);
        var byId = shop.Offers.ToDictionary(o => o.Id);
        Assert.Equal(80, GemPacks.BaseGems(byId[SurvIds.OfferGemsS]));
        Assert.Equal(500, GemPacks.BaseGems(byId[SurvIds.OfferGemsM]));
        Assert.Equal(1200, GemPacks.BaseGems(byId[SurvIds.OfferGemsL])); // Emberfang
        Assert.True(GemPacks.BaseGems(byId[SurvIds.OfferGemsL]) >= 600); // Stormcrest
        Assert.Equal(2800, GemPacks.BaseGems(byId[SurvIds.OfferGemsXl]));
        Assert.Equal(8000, GemPacks.BaseGems(byId[SurvIds.OfferGemsXxl]));
        Assert.Equal(18000, GemPacks.BaseGems(byId[SurvIds.OfferGemsMega]));
        Assert.True(GemPacks.BonusGems(byId[SurvIds.OfferGemsL], 9.99) > 0);
        Assert.True(GemPacks.BonusGems(byId[SurvIds.OfferGemsMega], 99.99) > GemPacks.BonusGems(byId[SurvIds.OfferGemsL], 9.99));
    }

    [Fact]
    public void First_purchase_doubles_gems_for_sandbox_grants()
    {
        var offer = Hook.Catalog().Stores.SelectMany(s => s.Offers).Single(o => o.Id == SurvIds.OfferGemsM);
        Assert.Equal(500, GemPacks.GrantsFor(offer, firstPurchase: false)[SurvIds.ResHard]);
        Assert.Equal(1000, GemPacks.GrantsFor(offer, firstPurchase: true)[SurvIds.ResHard]);
    }

    [Fact]
    public void Smallest_covering_pack_picks_the_cheapest_that_fills_the_shortfall()
    {
        var shop = Hook.Catalog().Stores.Single(s => s.Id == SurvIds.StoreGemShop);
        Assert.Equal(SurvIds.OfferGemsS, GemPacks.SmallestCovering(shop, 1)!.Id);
        Assert.Equal(SurvIds.OfferGemsS, GemPacks.SmallestCovering(shop, 80)!.Id);
        Assert.Equal(SurvIds.OfferGemsM, GemPacks.SmallestCovering(shop, 81)!.Id);
        Assert.Equal(SurvIds.OfferGemsL, GemPacks.SmallestCovering(shop, 600)!.Id); // Stormcrest
        Assert.Equal(SurvIds.OfferGemsL, GemPacks.SmallestCovering(shop, 1200)!.Id); // Emberfang
        Assert.Equal(SurvIds.OfferGemsXl, GemPacks.SmallestCovering(shop, 1201)!.Id);
        Assert.Null(GemPacks.SmallestCovering(shop, 0));
        Assert.Equal(SurvIds.OfferGemsMega, GemPacks.SmallestCovering(shop, 18000)!.Id);
        Assert.Null(GemPacks.SmallestCovering(shop, 18001));
    }

    [Fact]
    public void Shortfall_is_cost_minus_balance()
    {
        Assert.Equal(0, GemPacks.Shortfall(1200, 600));
        Assert.Equal(200, GemPacks.Shortfall(400, 600));
        Assert.Equal(0, GemPacks.Shortfall(0, 0));
    }

    [Fact]
    public void Sandbox_buy_can_grant_first_purchase_double()
    {
        var wallet = new Survival.Domain.Economy.Wallet();
        var store = new StoreSystem(Hook.Catalog().Stores, Hook.Products(), new SandboxPurchaseService(), wallet);
        var offer = store.FindOffer(SurvIds.OfferGemsS)!;
        store.BuySku(SurvIds.OfferGemsS, _ => { }, sandboxGrants: GemPacks.GrantsFor(offer, firstPurchase: true));
        Assert.Equal(160, wallet.Get(SurvIds.ResHard));
    }
}
