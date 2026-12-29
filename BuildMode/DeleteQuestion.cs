using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;

namespace BuildModeMod
{
    /// <summary>
    /// "Delete the whole house?" before something that others may be standing on goes, one question at a time for each
    /// player, and before something undo can't bring back. Anything else is deleted at once.
    /// </summary>
    internal static class DeleteQuestion
    {
        internal const string Keep = "Keep it";
        internal const string Yes = "Delete";
        /// <summary>Asked before what undo couldn't bring back (<c>Overlay.UndoBringsBack</c>).</summary>
        internal const string ForGood = "It stands in a mission place, so it can't be put back.";

        private static readonly Dictionary<ModPlayer, ModPrompt> Asked = new Dictionary<ModPlayer, ModPrompt>();

        /// <summary>Runs <paramref name="delete"/> once the player says so; it checks for itself that the piece is still there.</summary>
        internal static void Ask(ModPlayer player, string name, Action delete, string text) =>
            Ask(player, "Delete " + name + "?", text, new[] { Keep, Yes }, choice => delete());

        /// <summary>The same with other answers: <paramref name="chosen"/> gets any but the first, which keeps everything.</summary>
        internal static void Ask(ModPlayer player, string title, string text, string[] choices, Action<int> chosen)
        {
            if (player == null || Asked.TryGetValue(player, out var old) && old.Active) return;
            // The first choice has the cursor and answers Back, so it's the one that keeps.
            Asked[player] = ModNotify.Prompt(Plugin.Instance, player, title, text, choices, answer =>
            {
                if (answer.How == ModPromptEnd.Chosen && answer.Choice > 0) chosen(answer.Choice);
            }, new ModPromptOptions { BackChoice = 0 });
        }

        internal static bool IsOpen(ModPlayer player) => player != null && Asked.TryGetValue(player, out var prompt) && prompt.Active;

        /// <summary>This player's question goes unanswered.</summary>
        internal static void Close(ModPlayer player)
        {
            if (player == null || !Asked.TryGetValue(player, out var prompt)) return;
            Asked.Remove(player);
            prompt.Close();
        }

        /// <summary>Takes the questions away when nothing can be changed any more.</summary>
        internal static void Tick()
        {
            if (Asked.Count == 0 || Overlay.CanEdit) return;
            foreach (var prompt in Asked.Values.ToList()) prompt.Close();
            Asked.Clear();
        }
    }
}
