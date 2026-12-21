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
            Pending,
            Empty
        }

        public RowKind Kind;

        /// <summary>What keeps a row's view across rebuilds: the item, or the section for headings and pending lines.</summary>
        public object Key;

        public Item Item;
        public string Text;
        public string State;
        public bool Busy;

        public static PanelRow Heading(ContainerSection section, string label, string state)
        {
            return new PanelRow { Kind = RowKind.Heading, Key = section, Text = label, State = state };
        }

        public static PanelRow ForItem(ContainerSection section, Item item, bool busy)
        {
            return new PanelRow { Kind = RowKind.Item, Key = item, Item = item, Busy = busy };
        }

        public static PanelRow Pending(ContainerSection section)
        {
            return new PanelRow { Kind = RowKind.Pending, Key = PendingKey.For(section), Text = "Searching" };
        }

        public static PanelRow Empty(string text)
        {
            return new PanelRow { Kind = RowKind.Empty, Key = EmptyKey, Text = text };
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
    }
}
