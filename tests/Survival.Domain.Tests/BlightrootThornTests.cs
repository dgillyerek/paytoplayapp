using Survival.Domain.Roster;
using Survival.Domain.Runner;
using Xunit;

namespace Survival.Domain.Tests;

/// <summary>
/// Blightroot's runner thorn (Derek 2026-12-01: throw from the hand, hit harder, fire less, bigger projectile).
/// Cycle 1.15 -> 1.75 s so the fixed-speed swipe can reach contact frame 42 (1.4 s) before the thorn leaves
/// (needs at least 1.4 / 0.95 ≈ 1.47 s). A full doubling to 2.3 s moved the locked free wall from L31 to L27
/// and stopped a recruited Oakenshield joining on Level 1; 1.75 s is the longest cadence that keeps both.
/// Damage 14 -> 24 (~1.7x) so DPS stays a little above the old 14/1.15 (24/1.75 ≈ 13.7 vs 12.2).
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
    public void Blightroot_thorn_leaves_on_the_swipe_contact_frame_not_during_the_windup()
    {
        var unit = Runner.Catalog().Unit("blightroot");
        var clip = RunnerAttackTiming.ClipFor(unit.Roster)!.Value;
        var plan = RunnerAttackTiming.FoePlanFor(unit);
        Assert.True(clip.FixedSpeed);
        Assert.Equal(1f, plan.Speed);
        Assert.Equal(LockedBattleHits.BlightrootContactFrame / (float)BlenderRigAttackSpec.FrameRate, clip.ReleaseSeconds, 4);
        // The old 1.15 s cycle capped release at 0.95 * 1.15 = 1.09 s, before frame 42 (1.4 s).
        Assert.Equal(clip.ReleaseSeconds, plan.Release, 4);
        Assert.True(plan.Interval > clip.ReleaseSeconds, "the cycle must last past contact so the arm is forward when the thorn leaves");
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
