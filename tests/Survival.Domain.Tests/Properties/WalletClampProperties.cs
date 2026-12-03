using Survival.Domain.Economy;
using Survival.Domain.Ids;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// 369130ec "Prepare the 13+ Android launch and land the pending cleanup."
/// Wallet.Add used to add in 32-bit arithmetic and then clamp only the negative side, so
/// int.MaxValue + 1 wrapped to a negative and was stored as 0. CanAfford treated a negative
/// price as free, and Grant applied negative reward rows as spends.
/// </summary>
public class WalletClampProperties
{
    [Fact]
    public void Adding_past_int_max_saturates_instead_of_wrapping_to_zero()
    {
        // Minimal counterexample of the pre-fix wrap: MaxValue + 1 became 0.
        var wallet = new Wallet(new Dictionary<string, int> { [SurvIds.ResSoft] = int.MaxValue });
        Assert.Equal(int.MaxValue, wallet.Add(SurvIds.ResSoft, 1));
        Assert.Equal(int.MaxValue, wallet.Get(SurvIds.ResSoft));

        var near = new Wallet(new Dictionary<string, int> { [SurvIds.ResHard] = int.MaxValue - 10 });
        Assert.Equal(int.MaxValue, near.Add(SurvIds.ResHard, 100));
    }

    [Fact]
    public void Balances_stay_inside_zero_and_int_max_for_arbitrary_deltas()
    {
        PropertyCheck.For(400, rng =>
        {
            var before = rng.Next(2) == 0 ? rng.Int(0, 10_000) : rng.Int(int.MaxValue - 50_000, int.MaxValue);
            var delta = rng.Next(3) switch
            {
                0 => rng.Int(-before - 5, 0),
                1 => rng.Int(0, 50_000),
                _ => rng.Int(int.MaxValue - before, int.MaxValue),
            };
            if (delta == int.MinValue && before > 0)
            {
                // (long)before + int.MinValue is still negative; covered by the clamp below.
            }

            var wallet = new Wallet(new Dictionary<string, int> { [SurvIds.ResSoft] = before });
            var next = wallet.Add(SurvIds.ResSoft, delta);
            var sum = (long)before + delta;
            var expect = sum <= 0 ? 0 : sum >= int.MaxValue ? int.MaxValue : (int)sum;
            Assert.Equal(expect, next);
            Assert.InRange(next, 0, int.MaxValue);
            Assert.Equal(next, wallet.Get(SurvIds.ResSoft));
        });
    }

    [Fact]
    public void A_negative_price_is_not_affordable_and_does_not_spend()
    {
        PropertyCheck.For(200, rng =>
        {
            var before = rng.Int(0, 100_000);
            var price = rng.Int(int.MinValue, -1);
            var wallet = new Wallet(new Dictionary<string, int> { [SurvIds.ResHard] = before });
            Assert.False(wallet.CanAfford(SurvIds.ResHard, price));
            Assert.False(wallet.TrySpend(SurvIds.ResHard, price));
            Assert.Equal(before, wallet.Get(SurvIds.ResHard));

            var costs = new Dictionary<string, int> { [SurvIds.ResSoft] = price, [SurvIds.ResHard] = 1 };
            Assert.False(wallet.CanAfford(costs));
            Assert.False(wallet.TrySpend(costs));
            Assert.Equal(before, wallet.Get(SurvIds.ResHard));
        });
    }

    [Fact]
    public void Grant_ignores_non_positive_rows_and_never_shrinks_a_balance()
    {
        PropertyCheck.For(200, rng =>
        {
            var gold = rng.Int(0, 50_000);
            var gems = rng.Int(0, 5_000);
            var wallet = new Wallet(new Dictionary<string, int>
            {
                [SurvIds.ResSoft] = gold,
                [SurvIds.ResHard] = gems,
            });
            wallet.Grant(new Dictionary<string, int>
            {
                [SurvIds.ResSoft] = rng.Int(-10_000, 0),
                [SurvIds.ResHard] = rng.Next(2) == 0 ? 0 : rng.Int(1, 100),
                [SurvIds.ResWood] = rng.Int(-500, 40),
            });
            Assert.True(wallet.Get(SurvIds.ResSoft) >= gold);
            Assert.True(wallet.Get(SurvIds.ResHard) >= gems);
            Assert.True(wallet.Get(SurvIds.ResWood) >= 0);
        });
    }
}
