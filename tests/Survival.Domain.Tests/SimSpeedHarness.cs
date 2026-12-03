using System.Diagnostics;
using System.Globalization;
using Survival.Domain.Runner;

namespace Survival.Domain.Tests;

/// <summary>
/// Times the pacing sweep (required-scale bisection) and one battle-campaign economy, and locks the
/// sweep's outputs so a faster Step cannot move a win, a hero HP, or a required scale.
/// </summary>
public sealed class SimSpeedHarness
{
    [Fact]
    public void Pacing_sweep_outputs_stay_put()
    {
        var catalog = Runner.Catalog();
        var sw = Stopwatch.StartNew();
        var scale8 = BalanceReport.FindRequiredScale(catalog, catalog.ByNumber(8));
        var scale16 = BalanceReport.FindRequiredScale(catalog, catalog.ByNumber(16));
        var scaleMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        var run = BalanceReport.Sim(catalog, catalog.ByNumber(12), RunnerBalance.Uniform(catalog, 1));
        var simMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        var src = BalanceReport.Sources(catalog);
        var def = BalanceReport.LoadDef();
        var profile = def.Profiles.First(p => p.Id == "free");
        var eco = new RunnerEconomy(src, def, profile, _ => 1.0) { BattleCampaign = BattleCampaignMode.Grant };
        var timeline = eco.Run();
        var ecoMs = sw.Elapsed.TotalMilliseconds;

        var line = string.Create(CultureInfo.InvariantCulture,
            $"SPEED scale_ms={scaleMs:0.0} sim_ms={simMs:0.0} economy_ms={ecoMs:0.0} scale8={scale8:R} scale16={scale16:R} L12={run.Outcome}/{run.Kills}/{run.Hero.Hp}/{run.Seconds:R}/{run.Distance:R} clears={eco.CampaignClears.Count} days={eco.Daily.Count} L31={Day(timeline, 31)}");
        Console.WriteLine(line);

        // Locked from the pre-change sweep (Stopwatch, same calls). A faster Step must not move these.
        Assert.Equal(1.0430374913768239, scale8);
        Assert.Equal(1.7320498691939417, scale16);
        Assert.Equal(RunnerOutcome.Lost, run.Outcome);
        Assert.Equal(94, run.Kills);
        Assert.Equal(0, run.Hero.Hp);
        Assert.Equal(61.33274f, run.Seconds, 3);
        Assert.Equal(117.76192f, run.Distance, 3);
        Assert.Equal(29, eco.CampaignClears.Count);
        Assert.Equal(16, eco.Daily.Count);
        Assert.Equal("10", Day(timeline, 31));
    }

    private static string Day(IReadOnlyList<RunnerLevelOutcome> timeline, int number)
    {
        foreach (var o in timeline)
        {
            if (o.Number == number)
            {
                return o.ClearedDay?.ToString("R", CultureInfo.InvariantCulture) ?? "never";
            }
        }

        return "missing";
    }
}
