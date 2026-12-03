using Survival.Domain.Catalog;
using Survival.Domain.Economy;
using Survival.Domain.Energy;
using Survival.Domain.Ids;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// Balances and energy stay inside [0, int.MaxValue] across adds, spends and grants.
/// Held: 400 random wallet scripts and 200 random energy scripts (seed 20261203).
/// </summary>
public class WalletEnergyInvariants
{
    [Fact]
    public void Wallet_balances_never_go_negative_or_wrap_past_int_max()
    {
        InvariantCheck.For(400, rng =>
        {
            var wallet = new Wallet();
            var ids = new[] { SurvIds.ResSoft, SurvIds.ResHard, SurvIds.ResFood, SurvIds.ResWood, SurvIds.ResStone };
            for (var step = 0; step < 30; step++)
            {
                var id = ids[rng.Next(ids.Length)];
                switch (rng.Next(4))
                {
                    case 0:
                        wallet.Add(id, rng.Int(0, 100_000));
                        break;
                    case 1:
                        wallet.Add(id, rng.Int(int.MinValue / 4, -1));
                        break;
                    case 2:
                        wallet.TrySpend(id, rng.Int(0, wallet.Get(id) + 50));
                        break;
                    default:
                        wallet.Grant(new Dictionary<string, int> { [id] = rng.Int(-20, 500) });
                        break;
                }

                foreach (var key in ids)
                {
                    Assert.InRange(wallet.Get(key), 0, int.MaxValue);
                }
            }

            Assert.Equal(int.MaxValue, wallet.Add(SurvIds.ResSoft, int.MaxValue));
            wallet.Add(SurvIds.ResSoft, int.MaxValue);
            Assert.Equal(int.MaxValue, wallet.Get(SurvIds.ResSoft));
            Assert.False(wallet.TrySpend(SurvIds.ResHard, -1));
        });
    }

    [Fact]
    public void Energy_never_goes_negative_and_a_grant_does_not_wrap()
    {
        InvariantCheck.For(200, rng =>
        {
            var cost = rng.Int(0, 40);
            var energy = new EnergySystem(new EnergyConfig(
                "meter",
                rng.Int(0, 200),
                90,
                new Dictionary<string, int> { ["act"] = cost }));
            Assert.InRange(energy.Current, 0, int.MaxValue);
            for (var step = 0; step < 20; step++)
            {
                if (rng.Next(2) == 0)
                {
                    energy.TrySpend("act");
                }
                else
                {
                    energy.Grant(rng.Int(0, 500));
                }

                Assert.InRange(energy.Current, 0, int.MaxValue);
            }

            energy.Grant(int.MaxValue);
            energy.Grant(int.MaxValue);
            Assert.Equal(int.MaxValue, energy.Current);
            Assert.False(energy.TrySpend("missing"));
        });
    }
}
