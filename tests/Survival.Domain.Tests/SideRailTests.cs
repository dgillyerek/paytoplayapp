using System.Linq;
using Survival.Domain.View;
using Xunit;

namespace Survival.Domain.Tests;

public sealed class SideRailTests
{
    [Fact]
    public void Pinned_first_then_by_order()
    {
        var rail = new SideRail();
        rail.Register(new RailEntryDef("bounty", 0.39f));
        rail.Register(new RailEntryDef("orb", 0.30f));
        rail.Register(new RailEntryDef("runner", 5f, Pinned: true));
        Assert.Equal(new[] { "runner", "orb", "bounty" }, rail.Visible());
    }

    [Fact]
    public void Shows_all_entries_down_the_side_without_more()
    {
        var rail = new SideRail();
        for (var i = 0; i < 10; i++)
        {
            rail.Register(new RailEntryDef("e" + i, i));
        }

        var visible = rail.Visible();
        Assert.Equal(10, visible.Count);
        Assert.DoesNotContain(SideRail.MoreId, visible);
        Assert.False(rail.NeedsMore);
        Assert.Equal(0, rail.Overflow);
        Assert.Equal((0, 7), SideRail.Layout(7));

        var (_, yTop, _, yBottom) = SideRail.Slot(9, visible.Count);
        Assert.True(yTop >= 0.89f && yBottom <= 1.001f);
    }

    [Fact]
    public void Hidden_and_unregistered_entries_leave_the_rail()
    {
        var rail = new SideRail();
        var changes = 0;
        rail.Changed += () => changes++;
        rail.Register(new RailEntryDef("a", 1));
        rail.Register(new RailEntryDef("b", 2));
        rail.SetShown("a", false);
        Assert.Equal(new[] { "b" }, rail.Visible());
        rail.SetShown("a", true);
        rail.Unregister("b");
        Assert.Equal(new[] { "a" }, rail.Visible());
        Assert.False(rail.Register(new RailEntryDef(SideRail.MoreId, 0)));
        Assert.Equal(5, changes);
    }

    [Fact]
    public void Rail_slot_sits_on_the_left_edge_below_the_quest_strip()
    {
        var pack = TestPaths.LoadPack();
        var rail = pack.Hud["side_rail"];
        Assert.True(rail.XMin < 0.05f && rail.XMax < 0.2f);
        Assert.True(rail.YMax <= pack.Hud["quest_tracker"].YMin); // bottom-up fractions
    }
}
