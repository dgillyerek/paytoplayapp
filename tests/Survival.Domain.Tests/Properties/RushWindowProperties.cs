using Survival.Domain.Clock;
using Survival.Domain.Economy;
using Survival.Domain.Ids;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// 70b905cc "Timers: free finish only in the last min(5 min, half) of a timer".
/// A 30 s training used to be free the instant it started, because the free check was
/// "remaining &lt;= 300 s" and ignored how long the timer was.
/// 369130ec also saturates GemCost so a huge remaining time cannot cast to a negative gem price.
/// </summary>
public class RushWindowProperties
{
    [Fact]
    public void A_timer_is_not_free_the_instant_it_starts()
    {
        var rules = new RushRules();
        PropertyCheck.For(300, rng =>
        {
            var duration = 0.5 + (rng.Unit() * 20_000);
            var window = rules.FreeWindow(duration);
            Assert.True(window <= rules.FreeFinishSeconds + 1e-9);
            Assert.True(window <= (duration * 0.5) + 1e-9);
            Assert.False(rules.IsFree(duration, duration), $"duration {duration} was free at the start (window {window})");
            Assert.True(rules.IsFree(window, duration));
            if (window + 1e-6 < duration)
            {
                Assert.False(rules.IsFree(Math.Min(duration, window + 1e-3), duration));
            }
        });
    }

    [Fact]
    public void The_short_hero_training_that_used_to_be_free_immediately_now_waits()
    {
        // The reported case: a 30 s hero level-up, free window 5 min, was finishable at t = 0.
        var rules = new RushRules();
        Assert.False(rules.IsFree(30, 30));
        Assert.Equal(15, rules.FreeWindow(30), 6);
        Assert.True(rules.IsFree(15, 30));
        Assert.False(rules.IsFree(15.01, 30));
        Assert.True(rules.GemCost(30, 30) > 0);
        Assert.Equal(0, rules.GemCost(15, 30));
    }

    [Fact]
    public void Speedups_do_not_shrink_the_free_window_below_half_the_original_length()
    {
        // 80 s is under the old flat 5 min free check, so the pre-fix code finished it at once.
        // One speed-up minute leaves 20 s. That is inside half of the original 80 s (40 s) and outside
        // half of the shortened 20 s (10 s), so the window has to stay tied to the length at the start.
        var clock = new ManualClock(1_800_000_000);
        var queue = new TimerQueue(clock, new RushRules());
        Assert.True(queue.TryStart("hero.train.lyra", "lyra", 80, out var timer));
        Assert.False(queue.CanFinishFree(timer!.Id));
        Assert.Equal(80, timer.TotalSeconds, 6);

        var wallet = new Wallet(new Dictionary<string, int> { [SurvIds.ResSpeedupM] = 1 });
        Assert.Equal(1, queue.ApplySpeedups(timer.Id, wallet));
        Assert.Equal(80, timer.TotalSeconds, 6);
        Assert.Equal(20, timer.Remaining(clock.Now), 3);
        Assert.True(queue.CanFinishFree(timer.Id));
    }

    [Fact]
    public void Gem_cost_never_goes_negative_and_saturates_past_int_max()
    {
        var rules = new RushRules();
        Assert.Equal(int.MaxValue, rules.GemCost(1e16, 1e16));
        Assert.Equal(int.MaxValue, rules.GemCost(double.PositiveInfinity, 1));
        Assert.Equal(int.MaxValue, rules.GemCost(double.NaN, 60));
        Assert.Equal(0, rules.GemCost(0, 60));
        Assert.Equal(0, rules.GemCost(-5, 60));

        PropertyCheck.For(200, rng =>
        {
            var remaining = rng.Next(4) switch
            {
                0 => rng.Unit() * 10_000,
                1 => 1e10 + (rng.Unit() * 1e16),
                2 => double.NaN,
                _ => -rng.Unit() * 100,
            };
            var duration = rng.Unit() * 1e12;
            var cost = rules.GemCost(remaining, duration);
            Assert.InRange(cost, 0, int.MaxValue);
            var legacy = rules.GemCost(remaining);
            Assert.InRange(legacy, 0, int.MaxValue);
        });
    }
}
