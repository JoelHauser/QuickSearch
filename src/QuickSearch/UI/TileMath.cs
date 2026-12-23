using System.Collections.Generic;

namespace QuickSearch.UI
{
    /// <summary>Where a group's tiles (drawers, jackets) go on the card. No game types, so it is unit tested.</summary>
    internal static class TileMath
    {
        /// <summary>
        /// Tiles with the same <paramref name="line"/> (0 and up: a cabinet) share one row, however wide; the rows start at the
        /// same left edge, so their columns line up. Tiles with line -1 fill a row up to <paramref name="usable"/> and wrap,
        /// each row centred. Every row has <paramref name="caption"/> free above it, at <paramref name="lineY"/>.
        /// Returns the widest row's width; <paramref name="end"/> is where the last row ends, its gap included.
        /// </summary>
        public static float Place(List<float> w, List<float> h, List<int> line, float usable, float left, float top,
            float gapX, float gapY, float caption, List<float> x, List<float> y, List<float> lineY, out float end)
        {
            lineY.Clear();
            float widest = 0f;
            for (int start = 0; start < w.Count;)
            {
                int next = RowEnd(w, line, start, usable, gapX, out float width);
                widest = width > widest ? width : widest;
                start = next;
            }
            float room = widest > usable ? widest : usable;
            float at = top;
            for (int start = 0; start < w.Count;)
            {
                int next = RowEnd(w, line, start, usable, gapX, out float width);
                float row = line[start] >= 0 ? widest : width;
                float tx = left + (float)System.Math.Round((room - row) * 0.5f);
                float tallest = 0f;
                lineY.Add(at);
                at += caption;
                for (int k = start; k < next; k++)
                {
                    x[k] = tx;
                    y[k] = at;
                    tx += w[k] + gapX;
                    tallest = h[k] > tallest ? h[k] : tallest;
                }
                at += tallest + gapY;
                start = next;
            }
            end = at;
            return widest;
        }

        private static int RowEnd(List<float> w, List<int> line, int start, float usable, float gapX, out float width)
        {
            width = w[start];
            int end = start + 1;
            while (end < w.Count && line[end] == line[start] && (line[start] >= 0 || width + gapX + w[end] <= usable))
            {
                width += gapX + w[end];
                end++;
            }
            return end;
        }
    }
}
