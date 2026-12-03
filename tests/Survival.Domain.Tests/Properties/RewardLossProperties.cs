using Survival.Domain.Campaign;
using Survival.Domain.Ids;
using Survival.Domain.Runner;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// 7500f4ab "Battle: a defeat grants no rewards". A loss used to pay LossGoldShare of the stage gold.
/// 78094a0b "Runner polish: ... no rewards on a loss". A dead run used to pay kill gold and box gold.
/// </summary>
public class RewardLossProperties
{
    [Fact]
    public void A_battle_loss_pays_nothing_for_any_gold_share_and_any_stage_payout()
    {
        PropertyCheck.For(250, rng =>
        {
            var gold = rng.Int(0, 500_000);
            var gems = rng.Int(0, 5_000);
            var shards = rng.Int(0, 80);
            var chapter = rng.Next(2) == 0 ? 0 : rng.Int(1, 12);
            var rewards = new Dictionary<string, int> { [SurvIds.ResSoft] = gold };
            if (rng.Next(2) == 0)
            {
                rewards[SurvIds.ResFood] = rng.Int(0, 20_000);
            }

            var stage = new StageDef(
                "stage.prop",
                "Prop",
                Array.Empty<StageEnemyDef>(),
                rewards,
                shards > 0 ? "hero.lyra" : "",
                shards,
                gems,
                Chapter: chapter);
            var share = (rng.Unit() * 3) - 0.5;
            var replay = rng.Unit();
            var bundle = BattleRewards.For(stage, won: false, firstClear: rng.Next(2) == 0, share, replay);
            Assert.False(bundle.Won);
            Assert.False(bundle.FirstClear);
            Assert.Empty(bundle.Resources);
            Assert.Equal(0, bundle.Shards);
            Assert.Equal("", bundle.ShardHero);
        });
    }

    [Fact]
    public void The_old_loss_gold_share_would_have_paid_and_now_pays_zero()
    {
        // The pre-fix formula: round(gold * share / 10) * 10, for the shipped default share 0.25.
        var stage = new StageDef(
            "stage.keep",
            "Keep",
            Array.Empty<StageEnemyDef>(),
            new Dictionary<string, int> { [SurvIds.ResSoft] = 1000 },
            "hero.lyra",
            10,
            50);
        var loss = BattleRewards.For(stage, won: false, firstClear: true, lossGoldShare: 0.25);
        Assert.Empty(loss.Resources);
        Assert.Equal(0, loss.Shards);

        var win = BattleRewards.For(stage, won: true, firstClear: true, lossGoldShare: 0.25);
        Assert.Equal(1000, win.Resources[SurvIds.ResSoft]);
        Assert.True(win.Resources[SurvIds.ResHard] >= 50);
        Assert.Equal(10, win.Shards);
    }

    [Fact]
    public void A_lost_run_pays_no_gold_shards_or_chests_however_many_kills_it_had()
    {
        PropertyCheck.For(200, rng =>
        {
            var rewards = new RunnerRewardDef(
                rng.Int(0, 5_000),
                rng.Int(0, 200),
                rng.Int(0, 200),
                rng.Int(0, 20),
                rng.Next(2) == 0 ? "hero.rowan" : "");
            var level = new RunnerLevelDef(
                "runner.prop",
                "Prop",
                "hero.oakenshield",
                100,
                4,
                3,
                5,
                Array.Empty<RunnerRowDef>(),
                rewards);
            var result = new RunnerResult(
                level.Id,
                Won: false,
                Kills: rng.Int(0, 80),
                BoxesBroken: rng.Int(0, 40),
                BoxesMissed: rng.Int(0, 10),
                FollowersPeak: rng.Int(0, 9),
                FollowersLeft: 0,
                Distance: (float)(rng.Unit() * 100),
                Seconds: (float)(rng.Unit() * 200),
                Number: rng.Int(1, 50));
            var bundle = RunnerRewards.For(level, result);
            Assert.False(bundle.Won);
            Assert.Empty(bundle.Resources);
            Assert.Equal(0, bundle.Shards);
            Assert.Equal("", bundle.ShardHero);
        });
    }
}
