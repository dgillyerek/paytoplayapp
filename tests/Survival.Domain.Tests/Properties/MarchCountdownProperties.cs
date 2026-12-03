using Survival.Domain.World;

namespace Survival.Domain.Tests.Properties;

/// <summary>
/// 0e631c68 "Honor listed World march times with a live countdown."
/// The outbound leg used to ignore the listed march length. Remaining time is now the listed
/// seconds minus elapsed, and the leg completes only once that clock runs out.
/// </summary>
public class MarchCountdownProperties
{
    [Fact]
    public void Remaining_time_is_the_listed_march_minus_elapsed_and_never_goes_negative()
    {
        PropertyCheck.For(300, rng =>
        {
            var march = rng.Int(0, 900);
            var elapsed = (float)((rng.Unit() * (march + 30)) - 5);
            var left = WorldMarchLoop.RemainingSeconds(march, elapsed);
            var elapsedClamped = elapsed < 0f ? 0f : elapsed;
            var expect = Math.Max(0, march - (int)Math.Floor(elapsedClamped));
            Assert.Equal(expect, left);
            Assert.InRange(left, 0, march);

            if (elapsed >= 0f)
            {
                Assert.Equal(elapsed + 0.0001f >= march, WorldMarchLoop.TimedLegComplete(march, elapsed));
            }
        });
    }

    [Fact]
    public void A_ninety_second_march_still_has_time_left_after_one_second()
    {
        Assert.Equal(90, WorldMarchLoop.RemainingSeconds(90, 0f));
        Assert.Equal(89, WorldMarchLoop.RemainingSeconds(90, 1.2f));
        Assert.False(WorldMarchLoop.TimedLegComplete(90, 1.2f));
        Assert.Equal(0, WorldMarchLoop.RemainingSeconds(90, 90f));
        Assert.True(WorldMarchLoop.TimedLegComplete(90, 90f));
    }
}
