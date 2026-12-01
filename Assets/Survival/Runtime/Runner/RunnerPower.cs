#nullable enable
using System;
using System.Collections.Generic;

namespace Survival.Domain.Runner
{
    /// <summary>Squad strength vs required level power for runner_result telemetry.</summary>
    public sealed record RunnerPowerReport(
        double SquadPower,
        double RequiredPower,
        double Shortfall,
        int ShortfallPct,
        double Ratio);

    /// <summary>
    /// Evaluates a squad loadout's power against a runner level's calibrated required power (from
    /// <c>Golden/runner_balance.json</c>) using the same Lanchester DPS x HP formula as <c>RunnerBalance.Strength</c>.
    /// </summary>
    public static class RunnerPower
    {
        public static readonly double[] RequiredPowerTable =
        {
            0.385, 0.458, 0.6307, 0.5635, 0.7412, 0.898, 0.6744, 0.9631, 0.9286, 0.9062,
            0.8072, 0.9899, 1.2746, 1.6972, 1.453, 1.718, 2.0129, 1.7024, 2.3441, 2.6802,
            2.7716, 3.3784, 4.526, 5.3027, 7.5501, 7.191, 10.3642, 8.4252, 10.4275, 9.9013,
            14.8017, 14.314, 14.0977, 19.4111, 17.7699, 24.617, 21.1393, 20.3806, 18.2638, 24.0244,
            17.8242, 23.8784, 24.4675, 30.2825, 28.1476, 31.7949, 31.9892, 29.2846, 34.5203, 35.4798,
        };

        public static double RequiredPower(int levelNumber)
        {
            if (levelNumber <= 1)
            {
                return RequiredPowerTable[0];
            }

            if (levelNumber <= RequiredPowerTable.Length)
            {
                return RequiredPowerTable[levelNumber - 1];
            }

            return RequiredPowerTable[RequiredPowerTable.Length - 1] * Math.Pow(1.035, levelNumber - RequiredPowerTable.Length);
        }

        public static double SquadPower(RunnerCatalog catalog, RunnerLevelDef level, RunnerLoadout loadout)
        {
            level = RunnerOwnership.Gate(catalog, level, loadout);
            var cap = Math.Min(level.MaxFollowers, RunnerRules.MaxFollowers);
            var followers = new Dictionary<string, int>(StringComparer.Ordinal);
            var followerCount = 0;
            foreach (var r in level.Rows)
            {
                var b = r.Box;
                if (b != null && b.GivesUnits && followerCount < cap)
                {
                    var take = Math.Min(cap - followerCount, b.Count);
                    followers.TryGetValue(b.Unit, out var have);
                    followers[b.Unit] = have + take;
                    followerCount += take;
                }
            }

            double dps0 = 0, dps = 0, hp0 = 0, hp = 0;
            void Add(string unitId, int count, bool lead)
            {
                var u = catalog.Unit(unitId);
                var b = loadout.For(unitId);
                var d = u.Cycle > 0f ? u.Damage / u.Cycle : 0f;
                var h = lead ? u.Hp : RunnerRules.FollowerHp;
                dps0 += count * d;
                dps += count * d * b.DamageMul;
                hp0 += count * h;
                hp += count * h * b.HpMul;
            }

            Add(level.Hero, 1, true);
            foreach (var f in followers)
            {
                Add(f.Key, f.Value, false);
            }

            var damageMul = dps0 > 0 ? dps / dps0 : 1.0;
            var hpMul = hp0 > 0 ? hp / hp0 : 1.0;
            return damageMul * hpMul;
        }

        public static RunnerPowerReport Evaluate(RunnerCatalog catalog, RunnerLevelDef level, RunnerLoadout loadout)
        {
            var squad = SquadPower(catalog, level, loadout);
            var req = RequiredPower(level.Number);
            var ratio = req > 0 ? squad / req : 1.0;
            var shortfall = Math.Max(0.0, req - squad);
            var shortfallPct = req > 0 ? Math.Max(0, (int)Math.Round((1.0 - ratio) * 100.0)) : 0;
            return new RunnerPowerReport(squad, req, shortfall, shortfallPct, ratio);
        }
    }
}
