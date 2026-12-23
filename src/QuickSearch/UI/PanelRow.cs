using EFT.InventoryLogic;
using QuickSearch.Compat;

namespace QuickSearch.UI
{
    /// <summary>One line of the panel, as the session describes it. The panel decides how it looks.</summary>
    internal sealed class PanelRow
    {
        public enum RowKind
        {
            Heading,
            Item,
            /// <summary>An item the search hasn't reached: a grey block of its size, as the game's grid draws it.</summary>
            Unknown,
            /// <summary>Grid style: one of the container's grids, its cells drawn empty; the item rows after it sit inside it.</summary>
            Grid,
            /// <summary>Loot screen style: the game's own container view for one section, hosted on the card.</summary>
            Host,
            Pending,
            Empty,
            /// <summary>A cabinet's name over the row of its drawers, when a group has more than one cabinet.</summary>
            Caption
        }

        public RowKind Kind;

        /// <summary>What keeps a row's view across rebuilds: the item, or the section for headings and pending lines.</summary>
        public object Key;

        public Item Item;
        public string Text;
        public string State;
        public bool Busy;

        /// <summary>The loot screen's bottom-right value for the item (rich text), or empty.</summary>
        public string Value = string.Empty;

        /// <summary>False: the player hasn't examined it; shown as the game shows it (dark icon, "???").</summary>
        public bool Examined = true;

        /// <summary>The item's cells, unrotated (as its icon is drawn).</summary>
        public IntVec2 Cells;

        /// <summary>Grid style: true when the row sits inside the grid row before it, at <see cref="X"/>, <see cref="Y"/>.</summary>
        public bool InGrid;
        public int X;
        public int Y;
        public bool Rotated;

        /// <summary>For a grid row: the container section and which of its grids (for drops onto empty cells).</summary>
        public ContainerSection Section;
        public int GridIndex;

        /// <summary>For a grid row: its size in cells.</summary>
        public int GridWidth;
        public int GridHeight;

        /// <summary>For a heading: which row of tiles it goes in (<see cref="ContainerSection.Line"/>).</summary>
        public int Line = -1;

        public static PanelRow Caption(int line, string label)
        {
            return new PanelRow { Kind = RowKind.Caption, Key = label, Text = label, Line = line };
        }

        public static PanelRow Heading(ContainerSection section, string label, string state)
        {
            return new PanelRow { Kind = RowKind.Heading, Key = section, Text = label, State = state, Line = section.Line };
        }

        public static PanelRow ForItem(ContainerSection section, Item item, bool busy)
        {
            return new PanelRow { Kind = RowKind.Item, Key = item, Item = item, Busy = busy, Cells = CellsOf(item) };
        }

        /// <summary>
        /// Keyed by the item, like its row once found, so the same row turns into the item in place.
        /// Carries only the item's cell size (and, in a grid, its place): what the game's grid shows
        /// of an unsearched item.
        /// </summary>
        public static PanelRow ForUnknown(ContainerSection section, Item item)
        {
            return new PanelRow { Kind = RowKind.Unknown, Key = item, Cells = CellsOf(item) };
        }

        public static PanelRow ForGrid(ContainerSection section, int index, int width, int height)
        {
            return new PanelRow { Kind = RowKind.Grid, Key = new GridKey(section, index), GridWidth = width, GridHeight = height, Section = section, GridIndex = index };
        }

        /// <summary>Puts an item or unknown row at its place in the grid row before it.</summary>
        public PanelRow At(LocationInGrid location)
        {
            InGrid = true;
            X = location.x;
            Y = location.y;
            Rotated = location.r == ItemRotation.Vertical;
            return this;
        }

        /// <summary>For a host row: the game's view and its size at scale 1.</summary>
        public UnityEngine.RectTransform Host;
        public UnityEngine.Vector2 HostSize;

        /// <summary>For a host row: where the shown part (the grids) starts inside the view, at scale 1 (x right, y down).</summary>
        public UnityEngine.Vector2 HostOffset;

        public static PanelRow ForHost(ContainerSection section, UnityEngine.RectTransform host, UnityEngine.Vector2 size)
        {
            return new PanelRow { Kind = RowKind.Host, Key = new GridKey(section, -1), Host = host, HostSize = size, Section = section };
        }

        public static PanelRow Pending(ContainerSection section)
        {
            return new PanelRow { Kind = RowKind.Pending, Key = PendingKey.For(section), Text = "Searching" };
        }

        public static PanelRow Empty(string text)
        {
            return new PanelRow { Kind = RowKind.Empty, Key = EmptyKey, Text = text };
        }

        private static IntVec2 CellsOf(Item item)
        {
            try
            {
                return item.CalculateCellSize();
            }
            catch (System.Exception)
            {
                return new IntVec2(1, 1);
            }
        }

        private static readonly object EmptyKey = new object();

        /// <summary>A distinct key per section for its "Searching" line, so it never collides with the heading.</summary>
        private sealed class PendingKey
        {
            private readonly ContainerSection _section;

            private PendingKey(ContainerSection section)
            {
                _section = section;
            }

            public static PendingKey For(ContainerSection section) => new PendingKey(section);

            public override bool Equals(object obj) => obj is PendingKey other && other._section == _section;

            public override int GetHashCode() => _section != null ? _section.GetHashCode() * 31 + 7 : 7;
        }

        private sealed class GridKey
        {
            private readonly ContainerSection _section;
            private readonly int _index;

            public GridKey(ContainerSection section, int index)
            {
                _section = section;
                _index = index;
            }

            public override bool Equals(object obj) => obj is GridKey other && other._section == _section && other._index == _index;

            public override int GetHashCode() => (_section != null ? _section.GetHashCode() * 31 : 0) + _index * 7 + 3;
        }
    }
}
