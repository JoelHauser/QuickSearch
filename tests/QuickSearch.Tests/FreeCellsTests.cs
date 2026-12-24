using System.Collections.Generic;
using System.Linq;
using QuickSearch.UI;
using Xunit;

namespace QuickSearch.Tests
{
    public class FreeCellsTests
    {
        [Fact]
        public void A_two_cell_scope_misses_the_right_edge_but_fits_elsewhere()
        {
            // The 6x3 crate: the dragged sight lay at (5, 0), its cell counts as free; a weapon fills the rows below.
            var taken = new bool[6, 3];
            FreeCells.Take(taken, 0, 1, 6, 2);
            FreeCells.Take(taken, 0, 0, 3, 1);
            Assert.Equal(new[] { new KeyValuePair<int, int>(3, 0), new KeyValuePair<int, int>(4, 0) }, FreeCells.Spots(taken, 2, 1));
        }

        [Fact]
        public void Only_turned_when_the_free_cells_stand_upright()
        {
            var taken = new bool[3, 2];
            FreeCells.Take(taken, 0, 0, 2, 2);
            Assert.Empty(FreeCells.Spots(taken, 2, 1));
            Assert.Equal(new KeyValuePair<int, int>(2, 0), FreeCells.Spots(taken, 1, 2).Single());
        }

        [Fact]
        public void Nothing_in_a_full_grid_or_for_an_item_bigger_than_it()
        {
            var taken = new bool[2, 2];
            Assert.Empty(FreeCells.Spots(taken, 3, 1));
            FreeCells.Take(taken, -1, -1, 9, 9);
            Assert.Empty(FreeCells.Spots(taken, 1, 1));
        }
    }
}
