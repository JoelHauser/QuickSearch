using QuickSearch.UI;
using Xunit;

namespace QuickSearch.Tests
{
    public class WheelTurnTests
    {
        [Fact]
        public void The_cursor_has_the_selection_until_the_wheel_turns()
        {
            var turn = new WheelTurn();
            Assert.False(turn.Active);
            Assert.False(turn.Mouse(500f, 500f, true));
            turn.Take(100f, 100f);
            Assert.True(turn.Active);
        }

        [Fact]
        public void A_nudge_while_scrolling_keeps_the_wheel()
        {
            var turn = new WheelTurn();
            turn.Take(100f, 100f);
            Assert.False(turn.Mouse(103f, 98f, false));
            turn.Take(103f, 98f);
            Assert.False(turn.Mouse(107f, 98f, false));
            Assert.True(turn.Active);
        }

        [Fact]
        public void A_slow_move_still_takes_it_back_once()
        {
            var turn = new WheelTurn();
            turn.Take(100f, 100f);
            for (float x = 101f; x <= 106f; x++)
            {
                Assert.False(turn.Mouse(x, 100f, false));
            }
            Assert.True(turn.Mouse(107f, 100f, false));
            Assert.False(turn.Active);
            Assert.False(turn.Mouse(200f, 100f, false));
        }

        [Fact]
        public void A_click_takes_it_back_without_moving()
        {
            var turn = new WheelTurn();
            turn.Take(100f, 100f);
            Assert.True(turn.Mouse(100f, 100f, true));
        }

        [Theory]
        [InlineData(2, 127f)]
        [InlineData(5, 316f)]
        [InlineData(0, 0f)]
        public void An_unsearched_panel_is_as_big_as_its_grid(int cells, float size)
        {
            Assert.Equal(size, FitMath.GridSize(cells));
        }

        [Theory]
        [InlineData(28f, 53f, 50f, 48f)]   // airdrop crate: grown to a good size
        [InlineData(28f, 53f, 41f, 41f)]   // a low screen: as tall as fits
        [InlineData(28f, 36f, 50f, 36f)]   // very wide: as wide as the card gets
        [InlineData(56f, 100f, 90f, 56f)]  // a usual crate: as it was
        [InlineData(28f, 53f, 20f, 28f)]   // never smaller than before
        public void A_big_container_gets_a_bigger_card(float fit, float byWidth, float byHeight, float cell)
        {
            Assert.Equal(cell, FitMath.GrownCell(fit, 48f, byWidth, byHeight));
        }

        [Fact]
        public void The_unsearched_label_fits_its_panel_and_never_grows()
        {
            Assert.True(142.5f * FitMath.LabelScale(127f, 142.5f) <= 115.01f);
            Assert.Equal(1f, FitMath.LabelScale(316f, 142.5f));
            Assert.Equal(1f, FitMath.LabelScale(127f, 0f));
        }
    }
}
