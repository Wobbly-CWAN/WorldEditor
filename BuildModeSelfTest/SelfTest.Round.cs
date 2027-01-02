// The shared round in Build Mode's test, which drives launch M: with [SelfTest] Rows set it runs the list's rows (Round/),
// its own and the Map Editor test's, found by name.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BuildModeMod;
using ModdingToolkit;
using Round;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private string RoundRows => Config.Bind("SelfTest", "Rows", "", "The shared round: 'launch:M', or rows such as 'M24,M25'. Empty: the old sections.").Value.Trim();

        private string RoundWithout => Config.Bind("SelfTest", "RoundWithout", "", "Rows left out, as after a crash.").Value;

        private IEnumerator RoundRun()
        {
            var maps = Config.Bind("SelfTest", "Maps", "", "The shared round's folder of maps.").Value;
            if (maps.Length == 0) maps = RoundGame.DefaultMaps;
            List<RoundRow> rows;
            try { rows = RoundList.Pick(RoundRows, RoundWithout); }
            catch (ArgumentException e)
            {
                Check("round: the rows are known", false, e.Message);
                yield break;
            }
            var hosts = new List<object> { this };
            var other = PluginInstance("cwan.mapeditorselftest");
            if (other != null) hosts.Add(other);
            // Multiplayer's rows of this launch (M22, P05), found by name like the others.
            var theirs = PluginInstance("cwan.wobblyscript.selftest");
            if (theirs != null) hosts.Add(theirs);
            var driver = new RoundDriver(hosts)
            {
                Clock = () => Time.realtimeSinceStartup,
                Info = text => Info(text),
                Check = (what, ok, detail) => Check(what, ok, detail),
                Skip = (what, why) => Skip(what, why),
                Unclean = RoundGame.Unclean,
                Reload = () => ReloadWorld(new Outcome()),
            };
            yield return RoundArm();
            yield return driver.Run(rows, maps);
        }

        private bool _roundRuns;   // the spawn gate goes by what this world is now, not by what an earlier look said

        /// <summary>
        /// The spawn gate opens before the first row: Map Overlay makes objects in rows of the Map Editor's test too, and
        /// puts the game's own back after them.
        /// </summary>
        private IEnumerator RoundArm()
        {
            if (_runaSelf == null) yield break;
            _roundRuns = true;
            var back = new Outcome();
            yield return WaitCharacter(LocalPc(), back, 60f);
            _runaArmed = back.Ok && CatArm();
            Check("round: a new world of this run, achievements off, objects may be made", _runaArmed, back.Ok ? _catStop ?? "" : "no character");
        }

        private string RoundTake(string folder) =>
            PluginLoaded("cwan.mapoverlay") ? RoundGame.TakeOverlayFolder(folder) : "Map Overlay isn't loaded";

        private static void RoundCheck(string id, string text, bool ok, string detail = "") => Check(id + ": " + text, ok, detail);

        private static IEnumerator RoundShot(string topic, string name) => Shot("round-" + topic + "-" + name);

        private IEnumerator RoundTidy()
        {
            var players = Net.LocalPlayers.ToList();
            foreach (var p in players) ModMenu.Close(p);
            RoundGame.StopMode(this, "round tidying");
            RoundGame.Unload("round tidying");
            for (int i = 0; i < players.Count; i++)
            {
                if (PluginLoaded("cwan.buildmode")) RoundLand(players[i]);
                var pc = LocalPc(i);
                if (pc == null) continue;
                var body = pc.GetPlayerCharacter()?.GetPlayerBody();
                body?.GetLeftHand().ForceUngrab();
                body?.GetRightHand().ForceUngrab();
            }
            foreach (var p in players)
            {
                if (p.IsSeated != true && p.IsDead != true && p.IsKnockedOut != true) continue;
                bool done = false;
                p.Respawn(this, r => done = true);
                yield return Until(() => done, 30f);
            }
            yield return Wait(1f);
        }

        // Its own method, so a missing Build Mode fails here and nowhere else.
        private static void RoundLand(ModPlayer player) => BuildMode.CameraOf(player)?.Stop();
    }
}
