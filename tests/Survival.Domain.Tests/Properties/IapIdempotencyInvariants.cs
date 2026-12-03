using Survival.Domain.Economy;
using Survival.Domain.Iap;
using Survival.Domain.Ids;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// A receipt (Play purchase token) credits its server grants once. Later deliveries of that token confirm
/// and carry an empty grant map, so a wallet that applies every outcome does not double-pay.
/// Held: 40 tokens, each re-delivered 1..4 extra times (seed 20261203).
/// </summary>
public class IapIdempotencyInvariants
{
    private const string Gems = "com.brightmoatstudios.kingdomdefense.hard_m";

    [Fact]
    public void Each_receipt_grants_its_gems_once_however_many_times_the_store_redelivers_it()
    {
        InvariantCheck.For(40, rng =>
        {
            var store = new FakePlatformStore();
            var server = new FakeVerifier();
            var ledger = new MemoryAppliedPurchases();
            var products = IapRewardCatalogTests.Rewards().ProductsFor(Hook.Products().Values);
            var svc = new PurchaseService(store, server, ledger, products, AllowAllPurchaseGate.Instance);
            svc.Initialize();
            var wallet = new Wallet();
            svc.Unsolicited += outcome =>
            {
                if (outcome.Ok && outcome.Grants != null)
                {
                    wallet.Grant(outcome.Grants);
                }
            };

            var expected = 0;
            var tokens = rng.Int(1, 4);
            for (var t = 0; t < tokens; t++)
            {
                var gems = rng.Int(1, 5_000);
                var token = "tok-" + t + "-" + rng.Int(0, 1_000_000);
                var extra = rng.Int(1, 4);
                server.Answers.Enqueue(FakeVerifier.Granted((SurvIds.ResHard, gems)));
                for (var e = 0; e < extra; e++)
                {
                    server.Answers.Enqueue(FakeVerifier.Granted((SurvIds.ResHard, rng.Int(1, 9_000))));
                }

                store.Pay(Gems, token);
                expected += gems;
                for (var e = 0; e < extra; e++)
                {
                    store.Pay(Gems, token);
                }

                Assert.Equal(expected, wallet.Get(SurvIds.ResHard));
                Assert.True(ledger.Contains("gp:" + token));
            }
        });
    }
}
