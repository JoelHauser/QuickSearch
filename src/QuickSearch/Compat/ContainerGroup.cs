using System.Collections.Generic;
using EFT.Interactive;
using EFT.InventoryLogic;

namespace QuickSearch.Compat
{
    /// <summary>One container shown in a Quick Search panel: on its own, or one drawer/jacket of a group.</summary>
    internal sealed class ContainerSection
    {
        public LootableContainer Container;
        public SearchableItem Item;

        /// <summary>The heading over its items, e.g. "DRAWER 2"; null for a container shown alone.</summary>
        public string Label;

        /// <summary>The heading when its cabinet's name stands over the row it is in, e.g. "DRAWER 2".</summary>
        public string ShortLabel;

        /// <summary>The cabinet it belongs to (0, 1...): all of a cabinet's drawers go in one row. -1: rows fill up and wrap.</summary>
        public int Line = -1;

        /// <summary>The cabinet's name, when there is more than one, else null.</summary>
        public string LineLabel;

        public bool IsOpened;
    }

    /// <summary>
    /// Containers a looter mod groups together, as that mod worked them out: the sections in
    /// physical order (drawers top to bottom, jackets left to right) and the order to search them.
    /// </summary>
    internal sealed class ContainerGroup
    {
        public string Title;
        public List<ContainerSection> Display = new List<ContainerSection>();
        public List<ContainerSection> SearchOrder = new List<ContainerSection>();

        /// <summary>The mod's own "search every drawer/jacket automatically" setting.</summary>
        public bool AutoSearch = true;

        /// <summary>The mod's own "resume half-searched" setting.</summary>
        public bool ResumePartial = true;

        /// <summary>Cabinet Looter's "slide drawers open as they are searched".</summary>
        public bool SlideOpen;

        public string Source;
    }
}
