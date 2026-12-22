using QuickSearch.UI;
using Xunit;

namespace QuickSearch.Tests
{
    public class AnchorMathTests
    {
        [Fact]
        public void Card_at_the_containers_depth_sits_at_its_edge()
        {
            Assert.Equal(0.32f, AnchorMath.EdgeOffset(0.3f, 1f, 0.3f, 0.02f), 4);
        }

        [Fact]
        public void Raised_card_is_nearer_the_eyes_and_moves_in()
        {
            Assert.Equal(0.23f, AnchorMath.EdgeOffset(0.3f, 0.7f, 0.3f, 0.02f), 4);
        }

        [Fact]
        public void Wide_looking_front_is_followed_only_a_little()
        {
            Assert.Equal(0.3f + AnchorMath.MaxExtra + 0.02f, AnchorMath.EdgeOffset(3f, 1f, 0.3f, 0.02f), 4);
        }

        [Fact]
        public void A_bodys_long_search_area_does_not_push_the_card_away()
        {
            Assert.Equal(0.42f, AnchorMath.EdgeOffset(0.85f, 1f, 0.85f, 0.02f, 0.40f, 1f), 4);
            Assert.Equal(0.42f, AnchorMath.EdgeOffset(0f, 1f, 0.85f, 0.02f, 0.40f, 1f), 4);
        }

        [Fact]
        public void The_cap_shrinks_for_a_card_nearer_the_eyes()
        {
            Assert.Equal(0.32f, AnchorMath.EdgeOffset(0.85f, 0.75f, 0.85f, 0.02f, 0.40f, 1f), 4);
            Assert.Equal(0.26f, AnchorMath.EdgeOffset(2f, 0.3f, 0.85f, 0.02f, 0.40f, 1f), 4);
        }

        [Fact]
        public void The_cap_leaves_small_containers_alone()
        {
            Assert.Equal(0.32f, AnchorMath.EdgeOffset(0.3f, 1f, 0.3f, 0.02f, 0.40f, 1f), 4);
        }

        [Theory]
        [InlineData(0f, 1f)]
        [InlineData(0.3f, 0.1f)]
        public void Too_close_to_judge_uses_the_real_width(float slope, float depth)
        {
            Assert.Equal(0.32f, AnchorMath.EdgeOffset(slope, depth, 0.3f, 0.02f), 4);
        }
    }
}
