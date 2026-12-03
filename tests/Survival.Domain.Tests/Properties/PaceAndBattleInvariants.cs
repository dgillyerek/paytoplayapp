using Survival.Domain.Runner;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// The free-pace curve (days to clear) does not go backwards and the free wall stays at L31.
/// A progression seed lays out the same level twice, and a runner sim with the same steer seed
/// ends on the same hero HP, kills and distance.
/// </summary>
public class PaceAndBattleInvariants
{
    [Fact]
    public void The_free_pace_curve_is_monotonic_and_the_wall_stays_at_L31()
    {
        var report = BalanceReport.Get();
        Assert.Equal(FreePaceTarget.Wall, report.Wall("free"));

        double? previous = null;
        var missed = 0;
        foreach (var row in report.Rows["free"])
        {
            if (row.ClearedDay == null)
            {
                missed = row.Level;
                continue;
            }

            Assert.True(missed == 0, $"L{row.Level} cleared on day {row.ClearedDay} after L{missed} never cleared");
            if (previous != null)
            {
                Assert.True(row.ClearedDay.Value + 1e-9 >= previous.Value,
                    $"L{row.Level} cleared on day {row.ClearedDay} before L{row.Level - 1} on day {previous}");
            }

            previous = row.ClearedDay;
        }
    }

    [Fact]
    public void The_same_progression_seed_lays_out_the_same_level_and_a_different_seed_does_not()
    {
        var catalog = Runner.Catalog();
        var prog = catalog.Progression;
        Assert.NotNull(prog);
        InvariantCheck.For(12, rng =>
        {
            var seed = rng.Int(1, 1_000_000);
            var number = rng.Int(2, Math.Min(20, prog!.Count));
            var a = Layout(catalog, prog with { Seed = seed }, number);
            var b = Layout(catalog, prog with { Seed = seed }, number);
            Assert.Equal(a, b);
            var other = Layout(catalog, prog with { Seed = seed + 1 }, number);
            Assert.NotEqual(a, other);
        });
    }

    [Fact]
    public void A_runner_sim_with_the_same_steer_seed_replays()
    {
        var rows = @"{ ""at"": 8, ""kind"": ""enemy"", ""unit"": ""wolf"", ""count"": 2, ""spread"": 1.5 },
            { ""at"": 16, ""kind"": ""box"", ""hp"": 8, ""reward"": ""followers"", ""unit"": ""archer"", ""count"": 2 },
            { ""at"": 24, ""kind"": ""hazard"", ""hazard"": ""log"", ""width"": 1.5, ""damage"": 12 }";
        var catalog = Runner.Tiny(rows, length: 40f);
        InvariantCheck.For(8, rng =>
        {
            var seed = rng.Int(1, 1_000_000);
            var frames = rng.Int(30, 90);
            Assert.Equal(Play(catalog, seed, frames), Play(catalog, seed, frames));
        });
    }

    private static string Layout(RunnerCatalog catalog, RunnerProgressionDef prog, int number)
    {
        bool Has(string id) => catalog.Units.ContainsKey(id);
        float Speed(string id) => catalog.Units.TryGetValue(id, out var unit) ? unit.Speed : 0f;
        var level = RunnerProgression.Generate(catalog.First, prog, number, Has, Speed);
        var parts = new List<string> { level.Length.ToString("R"), level.Speed.ToString("R") };
        foreach (var row in level.Rows)
        {
            parts.Add($"{row.Kind}:{row.At:R}:{row.X:R}:{row.Unit}:{row.Count}:{row.Spread:R}");
        }

        return string.Join("|", parts);
    }

    private static string Play(RunnerCatalog catalog, int seed, int frames)
    {
        var steer = new Random(seed);
        var run = new RunnerRun(catalog, catalog.First);
        for (var i = 0; i < frames && !run.Over; i++)
        {
            run.SteerTo((float)((steer.NextDouble() * 8) - 4));
            run.Step(1f / 30f);
        }

        return $"{run.Outcome}|{run.Kills}|{run.Hero.Hp}|{run.Distance:R}|{run.Hero.X:R}|{run.BoxesBroken}";
    }
}
