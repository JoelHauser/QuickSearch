namespace QuickSearch.UI
{
    /// <summary>How far to the side of the container the card's near edge goes. No game types, so it is unit tested.</summary>
    internal static class AnchorMath
    {
        /// <summary>Closer than this (metres along the line of sight) the side of the container can't be judged by sight.</summary>
        public const float MinDepth = 0.2f;

        /// <summary>The front of a deep container looks wider than its middle; follow that only this far.</summary>
        public const float MaxExtra = 0.10f;

        /// <summary>
        /// Metres from the container's middle to the card's near edge.
        /// <paramref name="slope"/>: how far out the container's visible edge is per metre of depth
        /// (0 or less: unknown). <paramref name="spotDepth"/>: how deep the card hangs. A card raised above
        /// a low container hangs nearer to the eyes than the container does, so the same distance in metres
        /// looks wider: the offset shrinks with the depth so the card stays at the edge as seen.
        /// <paramref name="reach"/>: the container's real half width.
        /// </summary>
        public static float EdgeOffset(float slope, float spotDepth, float reach, float gap)
        {
            if (slope <= 0f || spotDepth < MinDepth)
            {
                return reach + gap;
            }
            float seen = slope * spotDepth;
            float most = reach + MaxExtra;
            return (seen < most ? seen : most) + gap;
        }
    }
}
