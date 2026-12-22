using QuickSearch.UI;
using Xunit;

namespace QuickSearch.Tests
{
    public class FitMathTests
    {
        private const float EightRows = 8 * 30f + 8f;

        [Fact]
        public void A_five_row_crate_is_shown_whole()
        {
            Assert.Equal(300f, FitMath.Viewport(300f, true, FitMath.GridRoom(1080f, 1.4f, 110f), EightRows));
        }

        [Fact]
        public void A_long_list_still_scrolls()
        {
            Assert.Equal(EightRows, FitMath.Viewport(300f, false, 600f, EightRows));
        }

        [Fact]
        public void The_whole_card_stays_on_screen()
        {
            float room = FitMath.GridRoom(1080f, 1.5f, 110f);
            Assert.True((room + 110f) * 1.5f <= 1080f);
        }

        [Fact]
        public void Cells_are_whole_pixels_and_do_not_switch_back_and_forth()
        {
            Assert.Equal(87f, FitMath.SnapCell(86.6f, 0f));
            Assert.Equal(87f, FitMath.SnapCell(86.4f, 87f));
            Assert.Equal(87f, FitMath.SnapCell(87.6f, 87f));
            Assert.Equal(88f, FitMath.SnapCell(87.8f, 87f));
        }

        [Fact]
        public void An_unknown_screen_size_does_not_collapse_the_card()
        {
            Assert.True(FitMath.GridRoom(0f, 1f, 110f) > 300f);
        }
    }
}
