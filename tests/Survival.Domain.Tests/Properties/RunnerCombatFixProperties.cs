using Survival.Domain.Runner;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// d9f149cd / merge c9c7d200 fix/runner-enemy-walk: walk loops play at ground speed / clip speed, not a flat 1x.
/// 6870fd0b: that rate is capped at 2x. Nightfang at 3x shuffled; 4.05 / 0.63 is ~6.4, so both caps bind,
/// and the regression that distinguishes 2x from the old 3x cap is a ratio strictly between them.
/// ad8267cb: a side hit costs SideHitMul (2x) the head-on damage.
/// bcd79ffa: a ranged shot kills a follower in exactly two hits (clamp to [13, 24] of 25 HP).
/// </summary>
public class RunnerCombatFixProperties
{
    [Fact]
    public void Walk_rate_tracks_ground_over_clip_and_never_exceeds_the_2x_ceiling()
    {
        // Distinguishes the 2x cap from the previous 3x cap. 2.5 is legal at MaxRate = 3 and illegal now.
        Assert.Equal(2f, RunnerWalkCadence.Rate(2.5f, 1f));
        Assert.Equal(2f, RunnerWalkCadence.Rate(4.05f, 0.63f));

        PropertyCheck.For(400, rng =>
        {
            var ground = (float)(0.05 + (rng.Unit() * 40));
            var clip = (float)(0.05 + (rng.Unit() * 8));
            var rate = RunnerWalkCadence.Rate(ground, clip);
            Assert.InRange(rate, 0.5f, 2f);
            var raw = ground / clip;
            if (raw > 2f)
            {
                Assert.Equal(2f, rate);
            }
            else if (raw < 0.5f)
            {
                Assert.Equal(0.5f, rate);
            }
            else
            {
                Assert.Equal(raw, rate, 5);
            }
        });

        Assert.Equal(1f, RunnerWalkCadence.Rate(0f, 4f));
        Assert.Equal(1f, RunnerWalkCadence.Rate(4f, 0f));
    }

    [Fact]
    public void A_side_hit_costs_twice_a_head_on_hit_and_a_follower_still_survives_one()
    {
        PropertyCheck.For(200, rng =>
        {
            var damage = rng.Int(0, 400);
            Assert.Equal(damage, RunnerRun.SideDamage(damage, side: false));
            var side = RunnerRun.SideDamage(damage, side: true);
            Assert.Equal((int)Math.Round(damage * RunnerRules.SideHitMul), side);
            if (damage > 0)
            {
                Assert.True(side > damage);
            }

            var hero = rng.Int(1, 200);
            var head = RunnerRun.FollowerTrapDamage(hero);
            var flank = RunnerRun.FollowerTrapDamage(hero, side: true);
            Assert.InRange(head, 1, RunnerRules.FollowerHp - 1);
            Assert.InRange(flank, 1, RunnerRules.FollowerHp - 1);
            Assert.True(flank >= head);
        });

        // The shipped spikes: 40 hero damage is 16 head-on and 24 from the side (one short of 25).
        Assert.Equal(16, RunnerRun.FollowerTrapDamage(40));
        Assert.Equal(24, RunnerRun.FollowerTrapDamage(40, side: true));
        Assert.Equal(80, RunnerRun.SideDamage(40, side: true));
    }

    [Fact]
    public void A_ranged_shot_never_one_shots_a_follower_and_always_kills_on_the_second_hit()
    {
        PropertyCheck.For(300, rng =>
        {
            var scaled = rng.Next(5) switch
            {
                0 => rng.Int(int.MinValue / 2, 0),
                1 => rng.Int(1, 12),
                2 => rng.Int(13, 24),
                3 => rng.Int(25, 10_000),
                _ => rng.Int(0, 80),
            };
            var hit = RunnerRules.RangedFoeHit(scaled);
            Assert.InRange(hit, (RunnerRules.FollowerHp + 1) / 2, RunnerRules.FollowerHp - 1);
            Assert.True(hit < RunnerRules.FollowerHp, "one ranged hit must leave a follower standing");
            Assert.True(hit * 2 >= RunnerRules.FollowerHp, "the second ranged hit must drop a fresh follower");
            if (scaled >= 13 && scaled <= 24)
            {
                Assert.Equal(scaled, hit);
            }
        });
    }
}
