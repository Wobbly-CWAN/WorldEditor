// s:scripted, version 0.4.0: what a script sets on a lamp and a gate, through MapOverlay's internal calls. Shown in the world
// and never in the file; Build Mode shows the map's state; the lamp's key wins; a new world starts clean. One picture at
// night at 1280 x 720, "rund-scripted": two lamps as a script has them, red and off, and the gate open. Before the picture,
// Hospital Doors (their own sensor off while a script holds them) and a garage door (its own button wins over a script).
using System.Collections;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string ScriptedGate = "3e15712ea1fe1f746845fe673f3ea312";

        private const string ScriptedDoor = "3a95f2eb41b3dc642b43ce56b9e4a4fa", ScriptedGarage = "1e3c9a5cc2dd1f544b83dbc285d8d8a4";

        private IEnumerator RundScriptedSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("scripted", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            try
            {
                var records = new StringBuilder();
                var middle = OnGround(_field + new Vector3(0f, 0f, -18f)) + Vector3.up * 0.05f;
                foreach (var (id, x) in new[] { ("sc-red", -6f), ("sc-off", 0f) })
                {
                    RundFloorLine(records, "floor-" + id, middle + new Vector3(x, 0f, 0f));
                    LampLine(records, id, Shapes.LampDome, middle + new Vector3(x, 3.2f, 0f));
                }
                records.Append(',').Append(RunaLine("sc-gate", ScriptedGate, "Gate", middle + new Vector3(8f, 0f, 0f)));
                // Over 10 m from the gate, which has a sensor too.
                records.Append(',').Append(RunaLine("sc-door", ScriptedDoor, "Doors", middle + new Vector3(20f, 0f, 0f)));
                records.Append(',').Append(RunaLine("sc-garage", ScriptedGarage, "Garage", middle + new Vector3(-16f, 0f, 0f)));
                var ready = new Outcome();
                yield return RundPlant("scripted", records, ready);
                if (!ready.Ok) yield break;
                BuildMode.CameraOf(p)?.Stop();
                yield return SetHour(LampNight);
                yield return Wait(8f);
                _store.Flush();
                string before = ScriptMap();
                Check("scripted 1: the gate starts shut", SwThing("sc-gate") is GameThing shut && shut.State() == 0, "no gate or not shut");

                yield return ScriptedSensorDoor(p);

                Overlay.ScriptColour("sc-red", 0xff0000);
                Overlay.ScriptBrightness("sc-red", 1.5f);
                Overlay.ScriptSwitch("sc-off", false);
                Overlay.ScriptSwitch("sc-gate", true);
                Check("scripted 1: read back at once",
                    !Overlay.ScriptIsOn("sc-off") && Overlay.ScriptIsOn("sc-gate") && Overlay.ScriptColourOf("sc-red") == 0xff0000, "");
                yield return Wait(8f);
                ScriptedShows("scripted 1", true);
                Check("scripted 1: the file is as before", ScriptMap() == before,
                    RunaLines(new[] { "sc-off", "sc-door" }));
                yield return ScriptedOwnButton();

                Screen.SetResolution(1280, 720, screen.mode);
                yield return Wait(2f);
                yield return Look("scripted", middle + new Vector3(1f, 5f, 14f), middle + new Vector3(1f, 1.5f, 0f), 2f);
                yield return Shot("rund-scripted");
                yield return EndCamera();

                BuildMode.Start(p);
                yield return Wait(8f);
                ScriptedShows("scripted 2, in Build Mode", false);
                Check("scripted 2: a script still reads its own", !Overlay.ScriptIsOn("sc-off"), "on");
                // A pack that ends while somebody builds: the doors, still held from step e, are let go.
                Overlay.ScriptSwitchReset("sc-door");
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(8f);
                ScriptedShows("scripted 3, after Build Mode", true);
                Check("scripted 3: let go while building, the doors have their sensor", SwSensorsOn("sc-door") > 0, $"{SwSensorsOn("sc-door")} on");

                Check("scripted 4: the key's call switches the lamp back on", Overlay.SetSwitch("sc-off", true, true), "refused");
                yield return Wait(1f);
                Check("scripted 4: the hand wins", Overlay.ScriptIsOn("sc-off") && LampLight("sc-off") is Light on && on.enabled, "still off");

                _store.Flush();
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check("scripted 5: the world loads again", false, again.Detail); yield break; }
                var field = new Outcome();
                yield return RunaField(field);
                if (!field.Ok) yield break;
                yield return RunaWait(() => RundLive("sc-red") != null && RundLive("sc-gate") != null, 30f, "the things after the reload");
                yield return Wait(5f);
                // Out of Build Mode, so the lamp is seen as in play.
                BuildMode.CameraOf(Player(0))?.Stop();
                yield return Wait(3f);
                Check("scripted 5: a new world starts clean", Overlay.ScriptColourOf("sc-red") != 0xff0000 && !Overlay.ScriptIsOn("sc-gate")
                    && LampLight("sc-red") is Light red && red.color.g > 0.2f, $"{Overlay.ScriptColourOf("sc-red"):x6}");
            }
            finally
            {
                Screen.SetResolution(screen.w, screen.h, screen.mode);
            }
            yield return EndCamera();
            yield return SetHour(LampDay);
            _rundDone = true;
        }

        // Hospital Doors open by their own sensor, which is off while a script holds them, except in Build Mode.
        private IEnumerator ScriptedSensorDoor(ModPlayer p)
        {
            yield return RunaWait(() => SwThing("sc-door") != null, 30f, "the doors");
            var door = SwThing("sc-door");
            var spots = door == null ? null : SwDoorway("sc-door", out _);
            if (spots == null) { Check("scripted door: it's there, and its doorway is known", false); yield break; }
            SwDoorway("sc-door", out var through);
            var spot = spots[0];
            Vector3 near = spot - through * 2f, far = spot - through * 10f;
            var got = new Outcome();
            string Now() => $"state {door.State()}, sensor colliders on {SwSensorsOn("sc-door")}";

            yield return StandUp(LocalPc(), near, spot);
            yield return SwUntil(door, true, 15f, got);
            Check("scripted door a: its own sensor opens it", got.Ok, got.Detail);
            if (!got.Ok) yield break;
            yield return StandUp(LocalPc(), far, spot);
            yield return SwUntil(door, false, 15f, got);
            Check("scripted door a: and shuts it", got.Ok, got.Detail);

            Overlay.ScriptSwitch("sc-door", false);
            yield return Wait(1f);
            yield return StandUp(LocalPc(), near, spot);
            bool shut = true;
            for (float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 3f;)
            {
                shut &= door.State() == 0;
                yield return null;
            }
            Check("scripted door b: held shut with the player at 2 m", shut && SwSensorsOn("sc-door") == 0, Now());
            Overlay.ScriptSwitchReset("sc-door");
            yield return SwUntil(door, true, 10f, got);
            Check("scripted door b: let go, it opens", got.Ok && SwSensorsOn("sc-door") > 0, got.Detail + ", " + Now());

            Overlay.ScriptSwitch("sc-door", true);
            yield return StandUp(LocalPc(), far, spot);
            yield return Wait(6f);
            Check("scripted door c: held open with the player away", door.State() == 1 && SwSensorsOn("sc-door") == 0, Now());
            Overlay.ScriptSwitchReset("sc-door");
            yield return SwUntil(door, false, 15f, got);
            Check("scripted door c: let go, it shuts", got.Ok, got.Detail + ", " + Now());
            // The state reads shut at the order; the sensor comes back when the leaves are solid and stand.
            var back = new Outcome();
            yield return Until(() => SwSensorsOn("sc-door") > 0, 10f, back);
            Check("scripted door c: its own sensor is back once its leaves stand", back.Ok, $"after {back.Seconds:F1} s, {Now()}");
            yield return StandUp(LocalPc(), near, spot);
            yield return SwUntil(door, true, 10f, got);
            Check("scripted door c: and it opens for who comes", got.Ok, got.Detail + ", " + Now());
            yield return StandUp(LocalPc(), far, spot);
            yield return SwUntil(door, false, 15f, got);

            Overlay.ScriptSwitch("sc-door", false);
            yield return Wait(1f);
            BuildMode.Start(p);
            yield return Until(() => SwSensorsOn("sc-door") > 0, 10f, got);
            Check("scripted door d: in Build Mode its sensor is on", got.Ok, Now());
            BuildMode.CameraOf(p)?.Stop();
            yield return Until(() => SwSensorsOn("sc-door") == 0, 10f, got);
            Check("scripted door d: out again, it's off", got.Ok, Now());

            // Open first, then the player steps in: put into a shut door, they are pushed out by its leaves while it opens.
            Overlay.ScriptSwitchReset("sc-door");
            yield return StandUp(LocalPc(), near, spot);
            yield return SwUntil(door, true, 15f, got);
            yield return RunaWait(() => !door.Underway, 15f, "the doors to stand open");
            yield return StandUp(LocalPc(), spot, spot + through);
            yield return GameWait(1.5f, 10f);
            Check("scripted door e: open with the player in it", door.State() == 1, Now());
            // The same question Map Overlay asks before it shuts a door.
            bool InDoorway() => Overlay.RecordPose("sc-door", out var pos, out var rot)
                && GameFields.InTheWay(GameFields.Doorway(Overlay.KindOf("sc-door").Key), null, pos, rot);
            var stood = Hips();
            bool there = InDoorway();
            Check("scripted door e: the player is in the doorway", there, $"{Now()}, hips at {stood:F2}");
            Overlay.ScriptSwitch("sc-door", false);
            float told = Time.time, real = Time.realtimeSinceStartup, next = 0f;
            int frame = Time.frameCount;
            bool closed = false;
            while (Time.time - told < 4f && Time.realtimeSinceStartup - real < 20f)
            {
                float since = Time.time - told;
                bool turned = !closed && door.State() == 0;
                if (turned || since >= next)
                {
                    Info($"[rund] scripted door e{(turned ? ", turned shut" : "")}: {since:F2} s of game time, {Time.realtimeSinceStartup - real:F2} real, "
                        + $"frame {Time.frameCount - frame}, state {door.State()}, underway {door.Underway}, in the doorway {InDoorway()}, moved {Vector3.Distance(Hips(), stood):F2} m");
                    if (since >= next) next += 0.25f;
                }
                closed |= turned;
                yield return null;
            }
            if (there)
            {
                Check("scripted door e: told to shut, it waits", door.State() == 1 && SwSensorsOn("sc-door") == 0 && !Overlay.ScriptIsOn("sc-door"), Now());
                Check("scripted door e: nobody is moved", Vector3.Distance(Hips(), stood) < 0.5f, $"{Vector3.Distance(Hips(), stood):F2} m");
            }
            else Skip("scripted door e: it waits, and nobody is moved", "the player isn't in the doorway");
            yield return StandUp(LocalPc(), far, spot);
            yield return SwUntil(door, false, 15f, got);
            Check("scripted door e: it shuts when they've gone", got.Ok && SwSensorsOn("sc-door") == 0, got.Detail + ", " + Now());
        }

        // A garage held as it usually is, opened as its own button would: it stays open, and the script reads that.
        private IEnumerator ScriptedOwnButton()
        {
            yield return RunaWait(() => SwThing("sc-garage") != null, 30f, "the garage");
            if (!(SwThing("sc-garage") is GameThing garage)) { Check("scripted garage f: it's there", false); yield break; }
            Overlay.ScriptSwitch("sc-garage", false);
            yield return Wait(2f);
            garage.Set(true);
            yield return Wait(2f);
            Check("scripted garage f: its button wins over a script", garage.State() == 1 && Overlay.ScriptIsOn("sc-garage"),
                $"state {garage.State()}, the script reads {Overlay.ScriptIsOn("sc-garage")}");
        }

        // Every record's line in the file's order, and what is kept beside them: which things are on or off.
        private string ScriptMap()
        {
            _store.Flush();
            return string.Join("\n", RunaRecords().Select(r => r.Line.Trim().TrimEnd(',')).ToArray()) + "\n" + ScriptStates();
        }

        private string ScriptStates() =>
            string.Join(",", MapFile.Parse(_store.Text).States.OrderBy(i => i, System.StringComparer.Ordinal).ToArray());

        // The two lamps and the gate as the script has them, or as the map does.
        private void ScriptedShows(string what, bool script)
        {
            var red = LampLight("sc-red");
            var off = LampLight("sc-off");
            var gate = SwThing("sc-gate");
            float strength = LampRules.Strength(Shapes.LampDome) * (script ? 1.5f : 1f);
            Check($"{what}: the red lamp", red != null && red.enabled && Mathf.Abs(red.intensity - strength) < 0.01f && (red.color.g < 0.01f) == script,
                red == null ? "no light" : $"{red.color} {red.intensity:F2}, wanted strength {strength:F2}");
            Check($"{what}: the other lamp", off != null && off.enabled != script, off == null ? "no light" : $"enabled {off.enabled}");
            Check($"{what}: the gate", gate != null && gate.State() == (script ? 1 : 0), gate == null ? "no gate" : $"state {gate.State()}");
        }
    }
}
