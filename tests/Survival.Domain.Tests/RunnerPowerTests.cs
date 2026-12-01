#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Survival.Domain.Campaign;
using Survival.Domain.Runner;
using Survival.Domain.Store;
using Xunit;

namespace Survival.Domain.Tests
{
    public sealed class RunnerPowerTests
    {
        private static RunnerCatalog Runner() =>
            RunnerCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, RunnerCatalog.FileName)));

        private static CampaignCatalog Campaign() =>
            CampaignCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, CampaignCatalog.FileName)));

        private static PowerPackCatalog Packs() =>
            PowerPackCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.CatalogDir, PowerPackCatalog.FileName)));

        [Fact]
        public void Required_power_table_matches_golden_runner_balance()
        {
            var json = JsonDocument.Parse(File.ReadAllText(BalanceGolden.SourcePath()));
            var golden = json.RootElement.GetProperty("required_power").EnumerateArray().Select(e => e.GetDouble()).ToArray();
            Assert.Equal(golden.Length, RunnerPower.RequiredPowerTable.Length);
            for (var i = 0; i < golden.Length; i++)
            {
                Assert.Equal(golden[i], RunnerPower.RequiredPowerTable[i], 4);
                Assert.Equal(golden[i], RunnerPower.RequiredPower(i + 1), 4);
            }
        }

        [Fact]
        public void Squad_power_matches_runner_balance_strength()
        {
            var runner = Runner();
            var campaign = Campaign();
            var packs = Packs();
            var level = runner.ByNumber(10);

            var free = RunnerLoadout.None;
            Assert.Equal(
                RunnerBalance.Strength(runner, level, free).Power,
                RunnerPower.SquadPower(runner, level, free),
                6);

            var trained = RunnerLoadout.From(runner, campaign, id => (12, 3));
            Assert.Equal(
                RunnerBalance.Strength(runner, level, trained).Power,
                RunnerPower.SquadPower(runner, level, trained),
                6);

            var boosted = trained.Boosted(runner, packs.BoostDamageMul, packs.BoostHpMul);
            Assert.Equal(
                RunnerBalance.Strength(runner, level, boosted).Power,
                RunnerPower.SquadPower(runner, level, boosted),
                6);
        }

        [Fact]
        public void Evaluate_reports_shortfall_when_underpowered_and_zero_when_over()
        {
            var runner = Runner();
            var level = runner.ByNumber(30);
            var weak = RunnerLoadout.None;
            var weakReport = RunnerPower.Evaluate(runner, level, weak);
            Assert.True(weakReport.Shortfall > 0);
            Assert.True(weakReport.ShortfallPct > 0);
            Assert.True(weakReport.Ratio < 1.0);
            Assert.Equal(Math.Max(0.0, weakReport.RequiredPower - weakReport.SquadPower), weakReport.Shortfall, 6);

            var strongMap = runner.Units.Values
                .Where(u => u.HeroId.Length > 0)
                .ToDictionary(u => u.Id, _ => new RunnerUnitBoost(8f, 8f));
            var strong = new RunnerLoadout(strongMap);
            var strongReport = RunnerPower.Evaluate(runner, level, strong);
            Assert.Equal(0.0, strongReport.Shortfall, 6);
            Assert.Equal(0, strongReport.ShortfallPct);
            Assert.True(strongReport.Ratio >= 1.0);
        }
    }
}
