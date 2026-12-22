namespace QuickSearch
{
    /// <summary>Logging gated by the Debugging settings. Callers pass finished strings only when enabled.</summary>
    internal static class Diagnostics
    {
        public static bool Enabled => Settings.DebugLogging != null && Settings.DebugLogging.Value;

        public static bool States => Enabled && Settings.LogStates.Value;

        public static bool Transfers => Enabled && Settings.LogTransfers.Value;

        public static void Debug(string message)
        {
            if (Enabled)
            {
                QuickSearchPlugin.Logger.LogInfo(message);
            }
        }

        public static void Error(string message)
        {
            QuickSearchPlugin.Logger.LogError(message);
        }

        public static void Warning(string message)
        {
            QuickSearchPlugin.Logger.LogWarning(message);
        }
    }
}
