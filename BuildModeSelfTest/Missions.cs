// Mission places and things, and the protection switch. The last section: it ends the
// test world's achievements for good, so that part only runs in the automatic run's own save slot.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string HorseId = "0cc446dde67e5aa40b148d76b174bb8c";       // Rocking Horse
        private const string HelicopterId = "0444036b39c68ad49a4308e5c289847e";  // Toy Helicopter
        private const string BarbellId = "b49008184a0af7f4083c88f8c3ecbe8d";     // Barbell
        private static readonly Vector3 HorseAt = new Vector3(414.427f, 23.83f, 267.494f);
        private static readonly Vector3 HelicopterAt = new Vector3(414.889f, 24.585f, 254.832f);
        private static readonly Vector3 BarbellAt = new Vector3(383.17f, 25.919f, 270.235f);
        // On the street. The barbell lies on a bench, its underside at the very top of what a standing player can point at.
        private const string DumpsterId = "4e3b8318a9112f24d84095e1a4d96ae0";
        private static readonly Vector3 DumpsterAt = new Vector3(255.396f, 21.242f, 257.46f);
        private static readonly Vector3 SpotAt = new Vector3(315.6f, 24.2f, 197.4f);

        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;

        private static ModWorldObject Horse() => Find(HorseId, HorseAt);
        private static ModWorldObject Helicopter() => Find(HelicopterId, HelicopterAt);
        private static ModWorldObject Barbell() => Find(BarbellId, BarbellAt);
        private static ModWorldObject Dumpster() => Find(DumpsterId, DumpsterAt);

        private static FieldInfo OverlayField(string name) => typeof(Overlay).GetField(name, Hidden);

        private IEnumerator MissionChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            try
            {
                ComputeMask();
                _store = (ModWorldStore)OverlayStore.GetValue(null);
                _file = StorePath();
                yield return Guard("missions: a clean world", CleanWorld(), 400f);
                yield return Guard("missions: a free thing, a special one, a mission spot", FreeAndSpecial(), 500f);
                yield return Guard("missions: a mission thing", MissionThing(), 300f);
                yield return Guard("missions: probe (logged only)", Probe(), 300f);
                // Last: it marks the world.
                yield return Guard("missions: the protection switch", Switch(), 600f);
                yield return DropJoinedPlayers();
            }
            finally
            {
                ModWorldObjects.Appeared -= count;
            }
        }

        private IEnumerator FreeAndSpecial()
        {
            yield return Home();
            var horse = Horse();
            Check("the rocking horse can be changed", horse != null && Overlay.Verdict(horse) == OverlayVerdict.Ok, $"{(horse == null ? "not found" : Overlay.Verdict(horse).ToString())}");
            if (horse == null) yield break;
            Check("it is fixed", Overlay.Fix(horse), Statuses());
            var reached = new Outcome();
            yield return Reload(reached);
            yield return Wait(3f);
            horse = Horse();
            Check("after an area reload the horse is still fixed", reached.Ok && horse != null && horse.IsFixed, horse == null ? "not found" : $"fixed {horse.IsFixed}");
            if (horse == null) yield break;
            Check("it is deleted", Overlay.Delete(horse), Statuses());
            yield return Wait(1f);
            var change = Overlay.Changes.FirstOrDefault(c => c.Deleted);
            Overlay.Restore(change);
            yield return WaitFor(() => Horse() != null && Overlay.Changes.Count == 0, 25f);
            Check("and put back", Horse() != null && Overlay.Changes.Count == 0, Statuses());

            var helicopter = Helicopter();
            Check("the toy helicopter does something special", helicopter != null && Overlay.Verdict(helicopter) == OverlayVerdict.Special && !Overlay.CanChange(helicopter),
                helicopter == null ? "not found" : Overlay.Verdict(helicopter).ToString());
            var couch = Couch();
            if (couch == null) yield break;
            var rotation = couch.GameObject.transform.rotation;
            bool onSpot = Overlay.CanPutAt(couch, SpotAt, rotation), beside = Overlay.CanPutAt(couch, SpotAt + Vector3.right * 3f, rotation);
            Check("the couch can't be put on the mission spot, and can 3 m beside it", !onSpot && beside, $"on {onSpot}, beside {beside}, box {couch.LocalBox.size:F2}");
        }

        private IEnumerator MissionThing()
        {
            var reached = new Outcome();
            yield return Travel(DumpsterAt.x, DumpsterAt.z, () => Dumpster() is ModWorldObject o ? PointingStand(o.GameObject) ?? Stand(o.GameObject, 0.5f) : null, reached);
            var dumpster = Dumpster();
            if (!reached.Ok || dumpster == null) { Check("the dumpster is reached", false, $"{reached.Detail}, dumpster {dumpster != null}"); yield break; }
            const string why = "A mission needs this, so it has to stay as it is.";
            Check("a mission needs the dumpster", Overlay.Verdict(dumpster) == OverlayVerdict.MissionThing, Overlay.Verdict(dumpster).ToString());
            yield return LockedWhileBuilding(why);
            bool fixedIt = Overlay.Fix(dumpster), deleted = Overlay.Delete(dumpster);
            Check("Fix and Delete refuse it", !fixedIt && !deleted && dumpster.IsValid && Overlay.Changes.Count == 0, $"fix {fixedIt}, delete {deleted}, {Statuses()}");
        }

        /// <summary>The same thing seen from build mode: outlined, and Use says why instead of picking it up.</summary>
        private IEnumerator LockedWhileBuilding(string why)
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return Begin(p, begun);
            if (!begun.Ok) yield break;
            var centre = Box(Dumpster().GameObject).center;
            yield return FlyTo(p, centre + Flat(LocalPc().GetPlayerTransform().position - centre) * 4f + Vector3.up * 1.5f);
            yield return LookAt(p, centre);
            yield return Wait(0.5f);
            bool on = Flying(p) && ModWorldObjects.At(BuildMode.CameraOf(p).Aim, 12f, BuildMode.Locked) == Dumpster();
            int outlined = Outlined();
            yield return Shot("locked-build");
            var seen = new Outcome();
            yield return TapSeeing(p, ModFlyButton.Use, why, seen);
            Check("build: Use on a thing a mission needs says why, and doesn't pick it up",
                on && outlined == 1 && seen.Ok && BuildMode.HeldBy(p) == null,
                $"pointed at it {on}, outlined {outlined}, line seen {seen.Ok}, then '{NotifyText(LocalPc(), "Upper center")}', held {Named(BuildMode.HeldBy(p))}");
            yield return Shot("locked-build-why");
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.5f);
        }

        // ------------------------------------------------------------------ probe

        private IEnumerator Probe()
        {
            yield return Home();
            foreach (var scene in ModWorldObjects.All.GroupBy(o => o.Origin.Scene).OrderBy(g => g.Key, StringComparer.Ordinal))
                Info($"[verdicts] {scene.Key}: {scene.Count()} loaded of {ModWorldObjects.Origins(scene.Key).Count} in the scene: "
                    + string.Join(", ", scene.GroupBy(Overlay.Verdict).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}").ToArray()));
            TimeTick("at the couch");
        }

        // The once-a-second part of Overlay.Tick, forced ten times.
        private static void TimeTick(string when)
        {
            var tick = typeof(Overlay).GetMethod("Tick", Hidden);
            var due = OverlayField("nextSecond");
            double total = 0, worst = 0;
            for (int i = 0; i < 10; i++)
            {
                due.SetValue(null, 0f);
                var watch = Stopwatch.StartNew();
                tick.Invoke(null, null);
                double ms = watch.Elapsed.TotalMilliseconds;
                total += ms;
                worst = Math.Max(worst, ms);
            }
            Info($"[verdicts] Overlay.Tick {when}: {total / 10:F2} ms on average, {worst:F2} ms at most, {ModWorldObjects.All.Count} objects");
        }

        // ------------------------------------------------------------------ the switch

        private static int Backups(string parent)
        {
            var folder = Path.Combine(parent, "CWAN-backups");
            return Directory.Exists(folder) ? Directory.GetDirectories(folder, "SaveSlot_*").Length : 0;
        }

        private static IEnumerator OpenProtect(ModPlayer p)
        {
            ModMenu.Close(p);
            yield return Wait(0.5f);
            yield return OpenFurniture(p);
            KitProbe.Press(p, FurniturePage.ProtectLabel);
            yield return Wait(0.6f);
        }

        private static bool Ours => Achievements.OffReason.Contains("cwan.mapoverlay:");

        private IEnumerator Switch()
        {
            if (!Auto.Value) { Skip("the protection switch: it ends the world's achievements", "only in the automatic run's own slot"); yield break; }
            if (Achievements.OffInThisWorld) { Skip("the protection switch", "the test world already earns no achievements: " + Achievements.OffReason); yield break; }
            // From the couch: the barbell's square is the next one, so it's loaded too.
            yield return Home();
            yield return WaitFor(() => Barbell() != null, 20f);
            var p = Player(0);
            if (p == null || Barbell() == null) { Check("switch: the barbell's square is loaded", false, $"player {p != null}"); yield break; }

            yield return OpenProtect(p);
            var rows = KitProbe.Rows(p);
            var focused = rows.FirstOrDefault(r => r.Focused);
            Check("switch: the page warns, and the cursor starts on keeping the protection",
                focused != null && focused.Label == FurniturePage.KeepButton && rows.Any(r => r.Label == FurniturePage.OffButton) && Fit(rows)
                    && Infos(p).Contains(FurniturePage.ProtectedLine) && Infos(p).Contains("never earn achievements") && Infos(p).Contains(FurniturePage.CopyLine),
                $"on '{focused?.Label}', '{Infos(p)}'; {Rows(p)}; {Fits(rows)}");
            yield return Shot("protect-page");
            ModMenu.Close(p);
            yield return Wait(0.5f);

            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            yield return Wait(5f);
            var p2 = Player(1);
            if (!joined.Ok || p2 == null) Check("switch: a second local player joins", false, ViewportRects());
            else
            {
                yield return OpenProtect(p2);
                var theirs = KitProbe.Rows(p2);
                var said = Overlay.TurnProtectionOff(p2);
                Check("switch: player 2 sees the state and no button, and can't turn it off",
                    !theirs.Any(r => r.Kind == "button") && Infos(p2).Contains(FurniturePage.PrimaryLine) && said == FurniturePage.PrimaryLine && Overlay.Protected && !Achievements.OffInThisWorld,
                    $"'{Infos(p2)}'; {Rows(p2)}; said '{said}'");
                yield return Shot("protect-player2");
                ModMenu.Close(p2);
            }
            yield return DropJoinedPlayers();
            yield return Wait(1f);

            var backup = OverlayField("backup");
            var real = backup.GetValue(null);
            try
            {
                backup.SetValue(null, (Func<ToolkitMod, string, string>)((m, r) => null));
                var said = Overlay.TurnProtectionOff(Player(0));
                Check("switch: when the world can't be copied, nothing changes and it says so",
                    said == "Couldn't copy your world, so nothing was changed. Is the disk full?" && Overlay.Protected && !Achievements.OffInThisWorld,
                    $"said '{said}', protected {Overlay.Protected}, off '{Achievements.OffReason}'");
            }
            finally { backup.SetValue(null, real); }

            // The setting alone, as the console's 'config' would set it.
            var setting = (WorldSetting<bool>)OverlayField("unprotected").GetValue(null);
            setting.Value = true;
            yield return Wait(1f);
            Check("switch: the setting alone does nothing in a world without the mark", Overlay.Protected && Overlay.Verdict(Barbell()) == OverlayVerdict.MissionThing,
                $"protected {Overlay.Protected}");
            Achievements.SwitchOffInThisWorld(this, "self-test");
            yield return Wait(1f);
            Check("switch: nor in a world another mod has marked", Achievements.OffInThisWorld && !Ours && Overlay.Protected && Overlay.Verdict(Barbell()) == OverlayVerdict.MissionThing,
                $"off '{Achievements.OffReason}', protected {Overlay.Protected}");
            p = Player(0);
            yield return OpenProtect(p);
            Check("switch: there the page says the world earns none already, and nothing about a copy", Infos(p).Contains(FurniturePage.AlreadyLine) && !Infos(p).Contains(FurniturePage.CopyLine) && KitProbe.Labels(p).Contains(FurniturePage.OffButton),
                $"'{Infos(p)}'; {Rows(p)}");
            ModMenu.Close(p);

            // Test only: take the other mark off again, so the real switch starts in an unmarked world.
            setting.Value = false;
            var mark = typeof(Achievements).Assembly.GetType("ModdingToolkit.AchievementsFeature").GetField("offBy", Hidden);
            ((WorldSetting<string>)mark.GetValue(null)).Value = "";
            yield return Wait(1f);
            if (Achievements.OffInThisWorld) { Check("switch: the test's own mark comes off again", false, Achievements.OffReason); yield break; }

            var saves = _file;
            for (int i = 0; i < 5; i++) saves = Path.GetDirectoryName(saves);
            int before = Backups(saves);
            yield return OpenProtect(p);
            KitProbe.Press(p, FurniturePage.OffButton);
            yield return Wait(2f);
            var barbell = Barbell();
            Check("switch: off: the world is copied, marked, and the barbell can be changed",
                Backups(saves) > before && Ours && !Overlay.Protected && barbell != null && Overlay.Verdict(barbell) == OverlayVerdict.Ok,
                $"backups {before} -> {Backups(saves)} under {saves}, off '{Achievements.OffReason}', protected {Overlay.Protected}");
            yield return Shot("protect-off");
            ModMenu.Close(p);
            if (barbell == null || Overlay.Protected) yield break;

            Check("switch: the barbell is deleted", Overlay.Delete(barbell), Statuses());
            yield return Wait(1f);
            yield return OpenProtect(p);
            KitProbe.Press(p, FurniturePage.OnButton);
            yield return Wait(1f);
            Check("switch: back on: achievements stay off, and the page counts the change",
                Overlay.Protected && Achievements.OffInThisWorld && Overlay.RefusedChanges == 1 && Infos(p).Contains("1 of your changes"),
                $"protected {Overlay.Protected}, refused {Overlay.RefusedChanges}, '{Infos(p)}'");
            yield return Shot("protect-on-again");
            ModMenu.Close(p);

            Overlay.Restore(Overlay.Changes.FirstOrDefault(c => c.Deleted));
            yield return WaitFor(() => Barbell() != null && !Overlay.Changes.Any(c => c.Deleted), 25f);
            yield return Wait(1f);
            barbell = Barbell();
            // The mission's delivery point compares only this id.
            var raw = barbell != null ? (barbell.GameObject.GetComponent<DynamicObject>().GetAssetIdRaw() ?? "").Replace("-", "").ToLowerInvariant() : null;
            Check("switch: put back: the barbell is there with its own id, locked again, achievements still off",
                barbell != null && raw == BarbellId && Overlay.Verdict(barbell) == OverlayVerdict.MissionThing && Achievements.OffInThisWorld && Overlay.Changes.Count == 0,
                barbell == null ? "not found" : $"id {raw}, {Overlay.Verdict(barbell)}, {Statuses()}");

            yield return LaneWithProtectionOff();
        }

        // Last of all: by the race's lane, the same places with protection on and off.
        private IEnumerator LaneWithProtectionOff()
        {
            var reached = new Outcome();
            yield return SeaGo(LaneSpot + new Vector3(-20f, 0f, 0f), true, reached);
            ModWorldObject platform = null, house = null;
            try
            {
                if (!reached.Ok) yield break;
                platform = Overlay.TakeShape(BuildMode.SeaKey, LaneSpot + Vector3.up * 6f, Quaternion.identity);
                house = Overlay.TakeShape(BuildMode.HouseKey, LaneSpot + Vector3.up * 14f, Quaternion.identity);
                if (platform == null || house == null) { Check("lane: a platform and a house are taken", false, $"{platform != null}, {house != null}"); yield break; }
                yield return Wait(1f);
                string on = Overlay.SeaProblem(platform, LaneSpot, Quaternion.identity);
                bool houseOn = Overlay.CanPutAt(house, LaneSpot, Quaternion.identity);
                var refused = Overlay.TurnProtectionOff(Player(0));
                yield return Wait(1f);
                string off = Overlay.SeaProblem(platform, LaneSpot, Quaternion.identity);
                bool houseOff = Overlay.CanPutAt(house, LaneSpot, Quaternion.identity);
                Check("lane: with protection on neither a platform nor a house goes in the race's lane, with it off both do",
                    on == LaneLine && !houseOn && refused == null && !Overlay.Protected && off == null && houseOff,
                    $"on: '{on}', house {houseOn}; off said '{refused}': '{off}', house {houseOff}");
                Overlay.TurnProtectionOn(Player(0));
                yield return Wait(1f);
            }
            finally
            {
                if (platform != null && platform.IsValid) Overlay.Discard(platform);
                if (house != null && house.IsValid) Overlay.Discard(house);
                foreach (var perch in _perches)
                    if (perch != null) UnityEngine.Object.Destroy(perch);
                _perches.Clear();
            }
        }
    }
}
