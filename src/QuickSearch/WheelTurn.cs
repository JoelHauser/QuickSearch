namespace QuickSearch
{
    /// <summary>
    /// Who has the selection while the cursor is up. A notch of the wheel gives it to the wheel, whose outline then shows; the
    /// mouse takes it back by moving a few pixels (a nudge from turning the wheel is not a move) or with a button.
    /// No game types, so it is unit tested.
    /// </summary>
    internal sealed class WheelTurn
    {
        /// <summary>Pixels the mouse may stray while the wheel is turned.</summary>
        public const float Slack = 6f;

        private float _x;
        private float _y;

        /// <summary>The wheel has the selection.</summary>
        public bool Active { get; private set; }

        /// <summary>The wheel was turned with the mouse at this point.</summary>
        public void Take(float x, float y)
        {
            Active = true;
            _x = x;
            _y = y;
        }

        public void Release()
        {
            Active = false;
        }

        /// <summary>Every frame with the cursor up. True when the mouse has just taken the selection back.</summary>
        public bool Mouse(float x, float y, bool pressed)
        {
            if (!Active)
            {
                return false;
            }
            float dx = x - _x;
            float dy = y - _y;
            if (!pressed && dx * dx + dy * dy <= Slack * Slack)
            {
                return false;
            }
            Active = false;
            return true;
        }
    }
}
