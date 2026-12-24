namespace QuickSearch.UI
{
    /// <summary>How tall the card's contents may be. No game types, so it is unit tested.</summary>
    internal static class FitMath
    {
        /// <summary>Room to assume when the screen's size isn't known yet.</summary>
        private const float Fallback = 460f;

        private const float ScreenMargin = 16f;

        /// <summary>
        /// The height left for a container's grids, in card units, with the whole card on screen:
        /// <paramref name="screen"/> is the canvas height, <paramref name="scale"/> the largest the card is drawn at,
        /// <paramref name="chrome"/> its header, bar and hints.
        /// </summary>
        public static float GridRoom(float screen, float scale, float chrome)
        {
            if (screen < 100f || scale <= 0f)
            {
                return Fallback;
            }
            float room = (screen - ScreenMargin) / scale - chrome;
            return room > 120f ? room : 120f;
        }

        /// <summary>
        /// A grid cell's size as a whole number of pixels, so every one of its thin lines is drawn the same.
        /// Keeps the <paramref name="current"/> size until the wanted one is clearly another, so a card swaying
        /// between two sizes doesn't keep switching.
        /// </summary>
        public static float SnapCell(float pixels, float current)
        {
            if (pixels < 4f)
            {
                return pixels;
            }
            float off = pixels - current;
            return off > -0.75f && off < 0.75f ? current : (float)System.Math.Round(pixels);
        }

        /// <summary>
        /// A big container's cell size on a card of its own. <paramref name="fit"/> is what the card's usual width gives; where
        /// that is under <paramref name="good"/> the card grows instead, as far as its widest and the screen's height allow.
        /// </summary>
        public static float GrownCell(float fit, float good, float byWidth, float byHeight)
        {
            float limit = byWidth < byHeight ? byWidth : byHeight;
            float grown = good < limit ? good : limit;
            return grown > fit ? grown : fit;
        }

        /// <summary>The game's size for this many grid cells in a row: 63 each, and the closing line.</summary>
        public static float GridSize(int cells)
        {
            return cells > 0 ? cells * 63f + 1f : 0f;
        }

        /// <summary>How much smaller a label is drawn to fit a panel's width (never bigger).</summary>
        public static float LabelScale(float panel, float label)
        {
            float room = panel - 12f;
            return label < 1f || label <= room ? 1f : room > 0f ? room / label : 0.1f;
        }

        /// <summary>
        /// The visible part of the contents. A list is cut to the "Visible rows" setting and scrolls; a container's
        /// grid is shown whole, since the cursor needs every cell.
        /// </summary>
        public static float Viewport(float content, bool grids, float gridRoom, float listLimit)
        {
            float limit = grids ? gridRoom : listLimit;
            return content < limit ? content : limit;
        }
    }
}
