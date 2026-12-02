using Survival.Domain.Roster;
using Survival.Domain.Runner;
using Xunit;

namespace Survival.Domain.Tests;

/// <summary>
/// Blightroot's runner throw (Derek 2026-12-01: a rock from the arm as he throws forward, bigger, harder, less often).
/// The visual is a tumbling mossy rock (BossRockMesh, scale 3.1) that leaves on the swipe's forward swing; cadence and
/// damage stay at cycle 1.75 s / 24, the values that keep the locked free wall at L31.
/// Release is LockedBattleHits.BlightrootContactFrame = 42 of the 80-frame "mutant swiping" take (52.6%, 1.4 s), the
/// frame the left claw is furthest forward (1.36 m). The Unity view prefers mixamorig:LeftHand when that bone is ahead
/// of the body, otherwise LeftForeArm.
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
        Assert.Equal(42, LockedBattleHits.BlightrootContactFrame);
        Assert.Equal(LockedBattleHits.BlightrootContactFrame / (float)BlenderRigAttackSpec.FrameRate, clip.ReleaseSeconds, 4);
        // The old 1.15 s cycle capped release at 0.95 * 1.15 = 1.09 s, before frame 42 (1.4 s).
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
