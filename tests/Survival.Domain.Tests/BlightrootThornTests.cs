using Survival.Domain.Roster;
using Survival.Domain.Runner;
using Xunit;

namespace Survival.Domain.Tests;

/// <summary>
/// Blightroot's runner throw (Derek 2026-12-01: a rock from the arm as he throws forward, bigger, harder, less often).
/// The visual is a tumbling mossy rock (BossRockMesh, scale 3.1) that leaves on the swipe's forward swing; cadence and
/// damage stay at cycle 1.75 s / 24, the values that keep the locked free wall at L31.
/// Release is LockedBattleHits.BlightrootThrowFrame = 39 of the 80-frame "mutant swiping" take (1.30 s): the left claw
/// has just come past his head (Derek 2026-12-02). The rock leaves the claw and flies one straight line to the target;
/// the locked battle's melee hit stays on BlightrootContactFrame 42.
/// </summary>
public sealed class BlightrootThornTests
{
    [Fact]
    public void Blightroot_throws_less_often_and_hits_harder()
    {
        var unit = Runner.Catalog().Unit("blightroot");
        Assert.Equal(24, unit.Damage);
        Assert.Equal(1.75f, unit.Cycle, 3);
        // 24/1.75 ≈ 13.71, a little above the old 14/1.15 ≈ 12.17.
        Assert.InRange(unit.Damage / unit.Cycle, 12.17f, 14.5f);
        Assert.True(unit.Cycle > 1.15f);
        Assert.True(unit.Damage > 14);
    }

    [Fact]
    public void Blightroot_rock_leaves_on_the_forward_swing_not_during_the_windup()
    {
        var unit = Runner.Catalog().Unit("blightroot");
        var clip = RunnerAttackTiming.ClipFor(unit.Roster)!.Value;
        var plan = RunnerAttackTiming.FoePlanFor(unit);
        Assert.True(clip.FixedSpeed);
        Assert.Equal(1f, plan.Speed);
        // Derek 2026-12-02: the rock leaves on its own throw frame, 39, the claw just past his head (38 "much better",
        // 42 and 49 too late). The battle's melee hit keeps its own contact frame (42).
        Assert.Equal(39, LockedBattleHits.BlightrootThrowFrame);
        Assert.True(LockedBattleHits.BlightrootThrowFrame < LockedBattleHits.BlightrootContactFrame);
        Assert.Equal(LockedBattleHits.BlightrootThrowFrame / (float)BlenderRigAttackSpec.FrameRate, clip.ReleaseSeconds, 4);
        // Not clipped by the cycle: the rock leaves on its frame itself (0.95 * 1.75 = 1.66 s cap, frame 39 = 1.30 s).
        Assert.True(clip.ReleaseSeconds <= unit.Cycle * 0.95f);
        Assert.Equal(clip.ReleaseSeconds, plan.Release, 4);
        Assert.True(plan.Interval > clip.ReleaseSeconds, "the cycle must last past contact so the arm is forward when the rock leaves");
        Assert.Equal("mixamorig:LeftHand", LockedBattleHits.Blightroot.StrikeBone);
    }

    [Fact]
    public void Malzareth_still_copies_blightroots_throw_cadence()
    {
        var c = Runner.Catalog();
        var b = c.Unit("blightroot");
        var m = c.Unit("malzareth");
        Assert.Equal(b.Damage, m.Damage);
        Assert.Equal(b.Cycle, m.Cycle);
    }
}
