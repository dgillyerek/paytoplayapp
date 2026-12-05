using Survival.Domain.Campaign;
using Xunit;

namespace Survival.Domain.Tests
{
    public class HeroesScreenRebuildTests
    {
        [Fact]
        public void ClosedScreenBuildsShell() => Assert.Equal(HeroesRebuild.Shell, HeroesScreen.Plan(false, false, false));

        [Fact]
        public void HeroTapOnlySwapsDetail() => Assert.Equal(HeroesRebuild.DetailOnly, HeroesScreen.Plan(true, false, false));

        [Fact]
        public void FoeTapOnlySwapsDetail() => Assert.Equal(HeroesRebuild.DetailOnly, HeroesScreen.Plan(true, true, true));

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void TabSwitchRedrawsBodyNotShell(bool shown, bool now) => Assert.Equal(HeroesRebuild.Body, HeroesScreen.Plan(true, shown, now));

        [Fact]
        public void StarRowDrawsOnFirstShow() => Assert.True(HeroesScreen.StarsNeedRedraw(-1, 0));

        [Fact]
        public void StarRowIgnoresTicksWithSameCount() => Assert.False(HeroesScreen.StarsNeedRedraw(2, 2));

        [Fact]
        public void StarRowRedrawsOnStarUp() => Assert.True(HeroesScreen.StarsNeedRedraw(2, 3));

        [Fact]
        public void BannerTextUsesTabTitleOnListPage()
        {
            Assert.Equal("HEROES", HeroesScreen.BannerText("HEROES", null));
            Assert.Equal("FOES", HeroesScreen.BannerText("FOES", ""));
        }

        [Fact]
        public void BannerTextShowsBreadcrumbOnDetailPage()
        {
            Assert.Equal("HEROES  \u203A  Sir Aldric", HeroesScreen.BannerText("HEROES", "Sir Aldric"));
            Assert.Equal("FOES  \u203A  Malakor", HeroesScreen.BannerText("FOES", "Malakor"));
        }

        [Fact]
        public void BackToListLabelIncludesChevronAndTabName()
        {
            Assert.Equal("\u2039 Heroes", HeroesScreen.BackToListLabel("Heroes"));
            Assert.Equal("\u2039 Foes", HeroesScreen.BackToListLabel("Foes"));
        }
    }
}
