#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Survival.Domain.Campaign;
using Survival.Domain.Ids;
using Survival.Domain.Serialization;

namespace Survival.Domain.Runner
{
    /// <summary>Who the squad of a level is made of, at full strength: the lead plus the follower chests in road order, up to the cap.</summary>
    public sealed record RunnerSquadShape(string Lead, IReadOnlyDictionary<string, int> Followers, float WeaponTotal, float RateTotal)
    {
        public static RunnerSquadShape Of(RunnerCatalog c, RunnerLevelDef level)
        {
            var cap = Math.Min(level.MaxFollowers, RunnerRules.MaxFollowers);
            var f = new Dictionary<string, int>(StringComparer.Ordinal);
            var n = 0;
            float weapon = 0f, rate = 0f;
            foreach (var r in level.Rows)
            {
                var b = r.Box;
                if (b == null)
                {
                    continue;
                }

                if (b.Kind == RunnerBoxKind.Weapon)
                {
                    weapon += b.Amount;
                }
                else if (b.Kind == RunnerBoxKind.Rate)
                {
                    rate += b.Amount;
                }
                else if (b.GivesUnits && n < cap)
                {
                    var take = Math.Min(cap - n, b.Count);
                    f.TryGetValue(b.Unit, out var have);
                    f[b.Unit] = have + take;
                    n += take;
                }
            }

            return new RunnerSquadShape(level.Hero, f, weapon, rate);
        }
    }

    /// <summary>One squad's numbers on one level (see <see cref="RunnerBalance.Strength"/>).</summary>
    public sealed record RunnerStrength(double DamageMul, double HpMul, double SquadDps, double SquadHp, double TimeToKill, double TimeToOverrun)
    {
        /// <summary>The uniform stat multiplier this loadout is worth: sqrt(damage share x HP share).</summary>
        public double Scale => Math.Sqrt(DamageMul * HpMul);

        /// <summary>Lanchester-style power vs an untrained squad: damage x HP.</summary>
        public double Power => DamageMul * HpMul;

        /// <summary>Time to be overrun / time to kill, per wave.</summary>
        public double PressureRatio => TimeToKill > 0 ? TimeToOverrun / TimeToKill : 0;
    }

    /// <summary>
    /// The runner's power math. A squad's strength on a level is the damage share and HP share its trained heroes add to
    /// the level's full squad (lead + follower chests): damage weighted by each unit's DPS, HP by each body's HP. The
    /// analytic pressure compares, per wave, the time the squad needs to kill the wave (wave HP / squad DPS at the end of the
    /// road) with the time the wave needs to overrun it (squad HP / wave DPS); the sim then says what actually wins.
    /// </summary>
    public static class RunnerBalance
    {
        public static RunnerStrength Strength(RunnerCatalog c, RunnerLevelDef level, RunnerLoadout loadout)
        {
            // The squad the player actually fields: chests naming an unowned hero hand out an owned one.
            level = RunnerOwnership.Gate(c, level, loadout);
            var shape = RunnerSquadShape.Of(c, level);
            double dps0 = 0, dps = 0, hp0 = 0, hp = 0;
            void Add(string unitId, int count, bool lead)
            {
                var u = c.Unit(unitId);
                var b = loadout.For(unitId);
                var d = u.Cycle > 0 ? u.Damage / u.Cycle : 0;
                var h = lead ? u.Hp : RunnerRules.FollowerHp;
                dps0 += count * d;
                dps += count * d * b.DamageMul;
                hp0 += count * h;
                hp += count * h * b.HpMul;
            }

            Add(shape.Lead, 1, true);
            foreach (var f in shape.Followers)
            {
                Add(f.Key, f.Value, false);
            }

            var squadDps = dps * (1 + shape.WeaponTotal) * (1 + shape.RateTotal);
            double waveHp = 0, waveDps = 0;
            var waves = 0;
            var last = float.MinValue;
            var firstAt = float.MaxValue;
            foreach (var r in level.Rows)
            {
                if (r.Kind != RunnerRowKind.Enemy && r.Kind != RunnerRowKind.Boss)
                {
                    continue;
                }

                // Rows within one beat are one wave.
                if (r.At - last > RunnerProgression.BeatMetres * 0.6f)
                {
                    waves++;
                }

                last = r.At;
                firstAt = Math.Min(firstAt, r.At);
                var u = c.Unit(r.Unit);
                var boss = r.Kind == RunnerRowKind.Boss;
                waveHp += r.Count * u.Hp * (boss ? level.BossHpMul : level.FoeHpMul);
                waveDps += r.Count * (u.Cycle > 0 ? (u.Ranged && !boss ? RunnerRules.RangedFoeHit((int)Math.Round(u.Damage * level.FoeDmgMul)) : u.Damage * level.FoeDmgMul) / u.Cycle : 0);
            }

            // A spread road (RunnerSpreadDef) has no gaps between beats any more: count one wave per beat of road instead.
            waves = Math.Max(1, Math.Max(waves, last > firstAt ? (int)Math.Round((last - firstAt) / RunnerProgression.BeatMetres) : 0));
            var ttk = squadDps > 0 ? waveHp / waves / squadDps : double.PositiveInfinity;
            var tto = waveDps > 0 ? hp / (waveDps / waves) : double.PositiveInfinity;
            return new RunnerStrength(dps0 > 0 ? dps / dps0 : 1, hp0 > 0 ? hp / hp0 : 1, squadDps, hp, ttk, tto);
        }

        /// <summary>A loadout that multiplies every squad unit's damage and HP by <paramref name="scale"/>.</summary>
        public static RunnerLoadout Uniform(RunnerCatalog c, double scale) =>
            new(c.Units.Values.Where(u => u.HeroId.Length > 0).ToDictionary(u => u.Id, _ => new RunnerUnitBoost((float)scale, (float)scale)));

        /// <summary>Gold of a clean win of <paramref name="level"/>: every enemy and box, plus the win gold (the real reward formula).</summary>
        public static int WinGold(RunnerLevelDef level)
        {
            var b = RunnerRewards.For(level, new RunnerResult(level.Id, true, level.EnemyCount + 1, level.BoxCount, 0, 0, 0, level.Length, 0f, level.Number));
            return b.Resources.TryGetValue(SurvIds.ResSoft, out var g) ? g : 0;
        }
    }

    /// <summary>Sim-calibrated required squad power per runner level (shipped in runner_balance.json so the client reads it in O(1)).</summary>
    public sealed class RunnerRequiredPower
    {
        public const string FileName = "runner_balance.json";

        public RunnerRequiredPower(IReadOnlyList<double> levels)
        {
            Levels = levels ?? Array.Empty<double>();
        }

        /// <summary>1-based level number at index number - 1.</summary>
        public IReadOnlyList<double> Levels { get; }

        /// <summary>Required power for level <paramref name="number"/> (0 when unknown).</summary>
        public double ForLevel(int number) => number >= 1 && number <= Levels.Count ? Levels[number - 1] : 0;

        public static RunnerRequiredPower Parse(string json)
        {
            var root = LayoutJson.Root(json, FileName);
            var list = new List<double>();
            if (root.TryGet("required_power", out var node) && node is JsonNode.Arr arr)
            {
                foreach (var item in arr.Items)
                {
                    if (item is JsonNode.Num n)
                    {
                        list.Add(n.Value);
                    }
                }
            }

            return new RunnerRequiredPower(list);
        }
    }

    /// <summary>Squad strength vs required level power for runner_result telemetry.</summary>
    public sealed record RunnerPowerReport(
        double SquadPower,
        double RequiredPower,
        double Shortfall,
        int ShortfallPct,
        double Ratio);

    /// <summary>
    /// Evaluates a squad loadout's power against a runner level's calibrated required power using
    /// <see cref="RunnerBalance.Strength"/>. The baked table mirrors shipped runner_balance.json.
    /// </summary>
    public static class RunnerPower
    {
        public static readonly double[] RequiredPowerTable =
        {
            0.6136, 0.5862, 0.7081, 0.4457, 0.9631, 1.0489, 1.078, 0.8898, 0.9869, 1.782,
            0.9173, 1.453, 1.3465, 1.7712, 2.6966, 4.4711, 3.7815, 3.4512, 8.9272, 8.5806,
            4.4711, 5.0351, 10.8818, 5.1124, 12.0325, 10.2699, 11.8507, 8.5025, 13.3862, 13.0242,
            16.8732, 14.2271, 16.467, 20.8833, 23.8784, 24.5421, 19.8294, 18.2638, 24.7674, 23.5175,
            17.4481, 24.2449, 21.2038, 33.7921, 34.4154, 33.6893, 32.5792, 27.2201, 37.2518, 37.2518,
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

        public static double SquadPower(RunnerCatalog catalog, RunnerLevelDef level, RunnerLoadout loadout) =>
            RunnerBalance.Strength(catalog, level, loadout).Power;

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
