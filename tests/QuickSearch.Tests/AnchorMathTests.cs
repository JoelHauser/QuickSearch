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

        [Theory]
        [InlineData(0f, 1f)]
        [InlineData(0.3f, 0.1f)]
        public void Too_close_to_judge_uses_the_real_width(float slope, float depth)
        {
            Assert.Equal(0.32f, AnchorMath.EdgeOffset(slope, depth, 0.3f, 0.02f), 4);
        }
    }
}
