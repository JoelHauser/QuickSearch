using System.Collections.Generic;

namespace QuickSearch.UI
{
    /// <summary>Where an item fits among the taken cells of a grid. No game types, so it is unit tested.</summary>
    internal static class FreeCells
    {
        /// <summary>Every top-left cell where width x height is free, top row first, left to right.</summary>
        public static IEnumerable<KeyValuePair<int, int>> Spots(bool[,] taken, int width, int height)
        {
            for (int y = 0; y + height <= taken.GetLength(1); y++)
            {
                for (int x = 0; x + width <= taken.GetLength(0); x++)
                {
                    if (IsFree(taken, x, y, width, height))
                    {
                        yield return new KeyValuePair<int, int>(x, y);
                    }
                }
            }
        }

        /// <summary>Marks an item's cells; the part of it outside the grid is ignored.</summary>
        public static void Take(bool[,] taken, int x, int y, int width, int height)
        {
            for (int cx = x < 0 ? 0 : x; cx < x + width && cx < taken.GetLength(0); cx++)
            {
                for (int cy = y < 0 ? 0 : y; cy < y + height && cy < taken.GetLength(1); cy++)
                {
                    taken[cx, cy] = true;
                }
            }
        }

        private static bool IsFree(bool[,] taken, int x, int y, int width, int height)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                for (int cy = y; cy < y + height; cy++)
                {
                    if (taken[cx, cy])
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
