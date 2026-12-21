namespace QuickSearch
{
    /// <summary>
    /// The subset of BepInEx ConfigurationManager's attributes this mod uses. ConfigurationManager
    /// reads these fields by name through reflection, so this class only has to match its shape;
    /// it does not reference ConfigurationManager.
    /// </summary>
#pragma warning disable 0649
    internal sealed class ConfigurationManagerAttributes
    {
        public int? Order;
        public bool? ReadOnly;
        public bool? IsAdvanced;
        public bool? HideDefaultButton;
    }
#pragma warning restore 0649
}
