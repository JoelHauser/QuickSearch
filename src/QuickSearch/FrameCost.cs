using System.Diagnostics;

namespace QuickSearch
{
    /// <summary>
    /// Measures what Quick Search costs per frame while a card is open (its Update: the session's
    /// checks, the card's placement and animation, rebuilds when the game reports a change), and
    /// with diagnostic logging on writes one line per card when it closes. Costs nothing
    /// measurable itself: one Stopwatch, no allocations.
    /// </summary>
    internal static class FrameCost
    {
        private static readonly Stopwatch Watch = new Stopwatch();
        private static long _total;
        private static long _worst;
        private static int _frames;

        /// <summary>Time spent this frame in the parts that can be slow, in Stopwatch ticks.</summary>
        public static long Values, Rows, Icons, Place, Views, Measure;

        /// <summary>A frame slower than this (microseconds) logs where its time went.</summary>
        private const double SlowFrame = 2000.0;

        public static void Begin()
        {
            Values = Rows = Icons = Place = Views = Measure = 0;
            Watch.Restart();
        }

        public static long Now() => Stopwatch.GetTimestamp();

        public static void End(bool cardOpen)
        {
            Watch.Stop();
            if (!cardOpen)
            {
                return;
            }
            long ticks = Watch.ElapsedTicks;
            double perTick = 1000000.0 / Stopwatch.Frequency;
            if (ticks * perTick > SlowFrame && Diagnostics.Enabled)
            {
                // Stopwatch ticks and timestamps share Stopwatch.Frequency.
                Diagnostics.Debug("Slow frame: " + (ticks * perTick).ToString("F0") + " us. Making the game's view " + (Views * perTick).ToString("F0") + " us, measuring it " + (Measure * perTick).ToString("F0") + " us, item values " + (Values * perTick).ToString("F0")
                                  + " us, laying out rows " + (Rows * perTick).ToString("F0") + " us (of which item icons " + (Icons * perTick).ToString("F0")
                                  + " us), placing the card " + (Place * perTick).ToString("F0") + " us.");
            }
            _total += ticks;
            if (ticks > _worst)
            {
                _worst = ticks;
            }
            _frames++;
        }

        /// <summary>Called when a card has closed: logs and resets.</summary>
        public static void Report()
        {
            if (_frames > 0 && Diagnostics.Enabled)
            {
                double perTick = 1000000.0 / Stopwatch.Frequency;
                Diagnostics.Debug("Frame cost while the card was open: average " + (_total * perTick / _frames).ToString("F0")
                                  + " us, worst " + (_worst * perTick).ToString("F0") + " us, over " + _frames + " frames.");
            }
            _total = 0;
            _worst = 0;
            _frames = 0;
        }
    }
}
