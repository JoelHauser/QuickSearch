using QuickSearch;
using Xunit;

namespace QuickSearch.Tests
{
    public class SelectionMathTests
    {
        // Rows are written as a string: H heading, I item, P "searching" line, E empty line.
        private static bool[] Selectable(string rows)
        {
            var result = new bool[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                result[i] = rows[i] == 'I';
            }
            return result;
        }

        private static object[] Keys(params object[] keys) => keys;

        private static readonly object A = new object(), B = new object(), C = new object(), D = new object();

        [Fact]
        public void FirstItemIsSelectedWhenNothingWasBefore()
        {
            Assert.Equal(1, SelectionMath.Resolve(Selectable("HII"), Keys(null, A, B), null, -1));
        }

        [Fact]
        public void NothingSelectableGivesMinusOne()
        {
            Assert.Equal(-1, SelectionMath.Resolve(Selectable("HP"), Keys(null, null), A, 1));
            Assert.Equal(-1, SelectionMath.Resolve(Selectable(""), Keys(), null, -1));
        }

        [Fact]
        public void SelectionFollowsItsItemWhenRowsAppearAbove()
        {
            // B was at 1; a newly found item A appears before it.
            Assert.Equal(2, SelectionMath.Resolve(Selectable("HII"), Keys(null, A, B), B, 1));
        }

        [Fact]
        public void SelectionStaysPutWhenNewItemsAppearBelow()
        {
            Assert.Equal(1, SelectionMath.Resolve(Selectable("HIIIP"), Keys(null, A, B, C, null), A, 1));
        }

        [Fact]
        public void TakingAnItemMovesToTheNextOne()
        {
            // A B C, B selected at 2 and taken: C slides up into 2.
            Assert.Equal(2, SelectionMath.Resolve(Selectable("HII"), Keys(null, A, C), B, 2));
        }

        [Fact]
        public void TakingTheLastItemMovesToThePreviousOne()
        {
            Assert.Equal(2, SelectionMath.Resolve(Selectable("HII"), Keys(null, A, B), C, 3));
        }

        [Fact]
        public void TakingTheFinalItemLeavesNothingSelected()
        {
            Assert.Equal(-1, SelectionMath.Resolve(Selectable("HE"), Keys(null, null), A, 1));
        }

        [Fact]
        public void TakenItemInAGroupSkipsToTheNextSelectableRowAcrossHeadings()
        {
            // Drawer 1: A (selected, taken). Drawer 2: D.
            Assert.Equal(2, SelectionMath.Resolve(Selectable("HHI"), Keys(null, null, D), A, 1));
        }

        [Fact]
        public void MoveSkipsHeadingsAndSearchingLines()
        {
            bool[] rows = Selectable("HIPHII");
            Assert.Equal(4, SelectionMath.Move(rows, 1, 1, wrap: false));
            Assert.Equal(1, SelectionMath.Move(rows, 4, -1, wrap: false));
        }

        [Fact]
        public void MoveStopsAtTheEndsWithoutWrapping()
        {
            bool[] rows = Selectable("HII");
            Assert.Equal(2, SelectionMath.Move(rows, 2, 1, wrap: false));
            Assert.Equal(1, SelectionMath.Move(rows, 1, -1, wrap: false));
        }

        [Fact]
        public void MoveWrapsWhenAsked()
        {
            bool[] rows = Selectable("HIIP");
            Assert.Equal(1, SelectionMath.Move(rows, 2, 1, wrap: true));
            Assert.Equal(2, SelectionMath.Move(rows, 1, -1, wrap: true));
        }

        [Fact]
        public void MoveWithASingleItemStaysPut()
        {
            Assert.Equal(1, SelectionMath.Move(Selectable("HIP"), 1, 1, wrap: true));
        }

        [Fact]
        public void MoveFromNoSelectionDoesNothing()
        {
            Assert.Equal(-1, SelectionMath.Move(Selectable("HI"), -1, 1, wrap: true));
        }
    }
}
