using System;
using System.Collections.Generic;
using System.Linq;

namespace BuildModeMod
{
    /// <summary>
    /// Build Mode is closed while a script's game mode is in control. Who is in control is asked every time: control may pass
    /// from one mode to the next without free roam in between, so nothing here counts changes.
    /// </summary>
    internal static class ModeRule
    {
        /// <summary>What a mode leaves on so that building goes on.</summary>
        internal const string Feature = "building";

        private static string Name(string name) => string.IsNullOrEmpty(name) ? "a game mode" : name;

        internal static string Refused(string name) => "Build Mode is closed while " + Name(name) + " is running.";

        internal static string Closed(string name) => "Build Mode closed: " + Name(name) + " is starting.";

        /// <summary>Why building can't start now; null when it can.</summary>
        internal static string Refusal(bool allowed, string name) => allowed ? null : Refused(name);

        /// <summary>A button that changes the world, outside building: it asks at the press.</summary>
        internal static void Press(bool allowed, string name, Action<string> say, Action press)
        {
            if (Refusal(allowed, name) is string game) say(game);
            else press();
        }

        /// <summary>
        /// The mode in control changed. Where building isn't allowed, nobody waits to start any more and every builder leaves:
        /// what they typed is kept first, while the window is still there. One builder's error doesn't stop another's.
        /// With nobody building, nothing is said.
        /// </summary>
        internal static void Changed<TPlayer, TSession>(bool allowed, string name, IEnumerable<TPlayer> waiting, Action forget,
            IEnumerable<TSession> sessions, Func<TSession, TPlayer> who, Action<TPlayer> keep, Action<TPlayer> menu,
            Action<TSession> leave, Action<TPlayer, string> say, Action<Exception> failed)
        {
            if (allowed) return;
            string line = Closed(name);
            var waited = waiting.ToList();
            var builders = sessions.ToList();   // leaving takes them out of the list
            forget();
            foreach (var player in waited) Try(() => say(player, line), failed);
            foreach (var session in builders)
            {
                var player = who(session);
                Try(() => keep(player), failed);
                Try(() => menu(player), failed);
                Try(() => leave(session), failed);
                Try(() => say(player, line), failed);
            }
        }

        private static void Try(Action step, Action<Exception> failed)
        {
            try { step(); }
            catch (Exception e) { failed(e); }
        }
    }
}
