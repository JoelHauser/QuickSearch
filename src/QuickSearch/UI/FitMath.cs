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
