using System.Collections.Generic;

namespace QuickSearch
{
    /// <summary>
    /// Where the selection sits in the list. Pure, no game types, so it is unit-tested
    /// (tests/QuickSearch.Tests). Rows are given as "is this row selectable" plus a key per row.
    /// </summary>
    internal static class SelectionMath
    {
        /// <summary>
        /// The selected row after the list changed. The selection follows its key: rows appearing
        /// elsewhere never move it. When its key is gone, the selection stays at the same place in
        /// the list (the next selectable row, or the last one), so taking an item moves on to the
        /// item after it. -1 when nothing is selectable.
        /// </summary>
        public static int Resolve(IReadOnlyList<bool> selectable, IReadOnlyList<object> keys, object selectedKey, int previousIndex)
        {
            int found = -1;
            int first = -1;
            int last = -1;
            int atOrAfterPrevious = -1;
            for (int i = 0; i < selectable.Count; i++)
            {
                if (!selectable[i])
                {
                    continue;
                }
                if (first < 0)
                {
                    first = i;
                }
                last = i;
                if (selectedKey != null && Equals(keys[i], selectedKey))
                {
                    found = i;
                }
                if (atOrAfterPrevious < 0 && previousIndex >= 0 && i >= previousIndex)
                {
                    atOrAfterPrevious = i;
                }
            }

            if (found >= 0)
            {
                return found;
            }
            if (first < 0)
            {
                return -1;
            }
            if (selectedKey == null || previousIndex < 0)
            {
                return first;
            }
            return atOrAfterPrevious >= 0 ? atOrAfterPrevious : last;
        }

        /// <summary>
        /// The next selectable row in <paramref name="direction"/> (+1 down, -1 up), skipping
        /// headings. Without wrapping, the selection stops at the ends.
        /// </summary>
        public static int Move(IReadOnlyList<bool> selectable, int index, int direction, bool wrap)
        {
            int count = selectable.Count;
            if (index < 0 || index >= count || direction == 0)
            {
                return index;
            }
            int step = direction > 0 ? 1 : -1;
            int candidate = index;
            for (int tries = 0; tries < count; tries++)
            {
                candidate += step;
                if (candidate < 0 || candidate >= count)
                {
                    if (!wrap)
                    {
                        return index;
                    }
                    candidate = (candidate + count) % count;
                }
                if (selectable[candidate])
                {
                    return candidate;
                }
            }
            return index;
        }
    }
}
