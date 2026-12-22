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
        /// One container's card hangs at most this far from its middle. The area a body can be searched in
        /// is about 1.7 m long, far wider than the body looks, and the card must not follow it out there.
        /// </summary>
        public const float SingleCap = 0.40f;

        /// <summary>A card raised towards the eyes is pulled in by no more than this factor.</summary>
        private const float MinShrink = 0.6f;

        /// <summary>
        /// Metres from the container's middle to the card's near edge.
        /// <paramref name="slope"/>: how far out the container's visible edge is per metre of depth
        /// (0 or less: unknown). <paramref name="spotDepth"/>: how deep the card hangs. A card raised above
        /// a low container hangs nearer to the eyes than the container does, so the same distance in metres
        /// looks wider: the offset shrinks with the depth so the card stays at the edge as seen.
        /// <paramref name="reach"/>: the container's real half width.
        /// <paramref name="cap"/>: the card never hangs further out than this at the container's own depth
        /// (<paramref name="depth"/>); nearer the eyes it is pulled in to look the same.
        /// </summary>
        public static float EdgeOffset(float slope, float spotDepth, float reach, float gap, float cap = float.MaxValue, float depth = 0f)
        {
            float offset;
            if (slope <= 0f || spotDepth < MinDepth)
            {
                offset = reach;
            }
            else
            {
                float seen = slope * spotDepth;
                float most = reach + MaxExtra;
                offset = seen < most ? seen : most;
                if (depth > spotDepth && cap < float.MaxValue)
                {
                    float nearer = spotDepth / depth;
                    cap *= nearer > MinShrink ? nearer : MinShrink;
                }
            }
            return (offset < cap ? offset : cap) + gap;
        }
    }
}
