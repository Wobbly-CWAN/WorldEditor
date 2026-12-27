namespace BuildModeMod
{
    /// <summary>Build mode's presses. No game types: the offline tests compile it.</summary>
    internal static class Presses
    {
        /// <summary>Seconds after a put-down or a cancel in which Use and Back don't count with empty hands.</summary>
        internal const float Settle = 0.4f;

        internal static bool TooSoon(float letGo, float now) => now - letGo < Settle;

        /// <summary>
        /// Whether the turn button that asked for "Another one" still doesn't turn: until it's been let go, and past the
        /// frame that reports the letting go as a tap. <paramref name="waiting"/> is set by the press.
        /// </summary>
        internal static bool TurnBlocked(ref bool waiting, float heldFor, bool tapped)
        {
            if (waiting && heldFor == 0f && !tapped) waiting = false;
            return waiting;
        }
    }
}
