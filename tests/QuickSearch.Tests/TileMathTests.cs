using System.Collections.Generic;
using System.Linq;
using QuickSearch.UI;
using Xunit;

namespace QuickSearch.Tests
{
    public class TileMathTests
    {
        private readonly List<float> _x = new List<float>();
        private readonly List<float> _y = new List<float>();
        private readonly List<float> _lineY = new List<float>();
        private float _end;

        private float Place(float caption, params int[] lines)
        {
            _x.AddRange(lines.Select(_ => 0f));
            _y.AddRange(lines.Select(_ => 0f));
            return TileMath.Place(lines.Select(_ => 81f).ToList(), lines.Select(_ => 100f).ToList(), lines.ToList(),
                284f, 10f, 4f, 16f, 12f, caption, _x, _y, _lineY, out _end);
        }

        [Fact]
        public void A_cabinets_four_drawers_share_one_row()
        {
            Assert.Equal(4 * 81f + 3 * 16f, Place(0f, 0, 0, 0, 0));
            Assert.All(_y, y => Assert.Equal(4f, y));
            Assert.Equal(new[] { 10f, 107f, 204f, 301f }, _x);
            Assert.Equal(116f, _end);
        }

        [Fact]
        public void Three_cabinets_are_three_rows_with_a_name_over_each()
        {
            Place(18f, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2);
            Assert.Equal(new[] { 22f, 152f, 282f }, _y.Distinct());
            Assert.Equal(new[] { 4f, 134f, 264f }, _lineY);
            Assert.Equal(_x.Take(4), _x.Skip(8));
        }

        [Fact]
        public void A_cabinet_with_fewer_drawers_keeps_the_columns()
        {
            Place(18f, 0, 0, 0, 0, 1, 1);
            Assert.Equal(_x.Take(2), _x.Skip(4));
        }

        [Fact]
        public void Jackets_still_wrap_and_centre()
        {
            Assert.True(Place(0f, -1, -1, -1, -1) <= 284f);
            Assert.Equal(new[] { 4f, 4f, 4f, 116f }, _y);
            Assert.True(_x[3] > _x[0]);
        }
    }
}
