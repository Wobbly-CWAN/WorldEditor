// s:name, version 0.4.0: a name for a placed thing, typed in its Change window by keyboard and by pad, undone, redone and
// kept over a world reload. One picture of the window at 1280 x 720, "rund-name-window".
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
        private const string NameRowLabel = "Name";

        private IEnumerator RundNameSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("name", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            try
            {
                var records = new StringBuilder(RunaLine("nm-gate", PoshGate2, "nm-gate", OnGround(_field + new Vector3(-6f, 0f, -18f))));
                RundLine(records, "nm-lamp", Shapes.LampDome, OnGround(_field + new Vector3(6f, 0f, -16f)) + Vector3.up * 2f, 0f, 1f, 0.5f, 1f);
                var ready = new Outcome();
                yield return RundPlant("name", records, ready);
                if (!ready.Ok) yield break;
                yield return Wait(3f);
                var aims = new[] { "nm-gate", "nm-lamp" }.ToDictionary(id => id, id => Box(RundLive(id).GameObject).center);

                // The gate by keyboard: the field, then Enter.
                yield return NameOpen(p, "nm-gate", aims["nm-gate"]);
                NameRowIs(p, "name 1: the gate", "", true);
                Check("name 1: typing is taken", KitProbe.Type(p, NameRowLabel, "  Main   gate ") is null, KitProbe.Help(p));
                yield return Wait(1f);
                Check("name 1: the gate is named, trimmed, and the window says so",
                    NameOfRecord("nm-gate") == "Main gate" && (KitProbe.Window(p)?.Title ?? "").EndsWith("\"Main gate\"") && Overlay.Changes.Any(c => c.Label == "Main gate"),
                    $"label '{NameOfRecord("nm-gate")}', title '{KitProbe.Window(p)?.Title}'");
                Check("name 1: < and > are refused", KitProbe.Type(p, NameRowLabel, "a<b") != null && NameOfRecord("nm-gate") == "Main gate", KitProbe.Help(p));
                yield return Wait(0.5f);
                KitProbe.Window(p)?.Close();
                yield return Wait(1f);
                yield return NameLook(p, aims["nm-gate"]);
                Check("name 1: the line at the gate shows its name", RundTitle(p) == Overlay.NameOf(RundLive("nm-gate")) + " \"Main gate\"", RundTitle(p));

                // The lamp by pad: the answer of the game's on-screen keyboard.
                yield return NameOpen(p, "nm-lamp", aims["nm-lamp"]);
                KitProbe.ForcePad(true);
                yield return Wait(0.5f);
                Check("name 2: the pad's keyboard is taken", KitProbe.PadType(p, NameRowLabel, "Porch light") is null, KitProbe.Help(p));
                yield return Wait(1f);
                Check("name 2: the lamp is named", NameOfRecord("nm-lamp") == "Porch light", $"label '{NameOfRecord("nm-lamp")}'");
                Check("name 2: the same name as the gate, in other capitals", KitProbe.PadType(p, NameRowLabel, "MAIN GATE") is null, KitProbe.Help(p));
                yield return Wait(1f);
                Check("name 2: the window says two things have it", Infos(p).Contains("2 things have this name."), Infos(p));
                KitProbe.ForcePad(null);
                KitProbe.Window(p)?.Close();
                yield return Wait(1f);

                yield return Tap(p, ModFlyButton.Undo);
                yield return Wait(1f);
                Check("name 3: undo gives the lamp its own name again", NameOfRecord("nm-lamp") == "Porch light", $"label '{NameOfRecord("nm-lamp")}'");
                yield return Tap(p, ModFlyButton.Undo);
                yield return Wait(1f);
                Check("name 3: another undo takes it off", NameOfRecord("nm-lamp") == null && NameOfRecord("nm-gate") == "Main gate",
                    $"lamp '{NameOfRecord("nm-lamp")}', gate '{NameOfRecord("nm-gate")}'");
                yield return Tap(p, ModFlyButton.Redo);
                yield return Wait(1f);
                Check("name 3: redo puts it back", NameOfRecord("nm-lamp") == "Porch light", $"label '{NameOfRecord("nm-lamp")}'");

                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);
                _store.Flush();
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check("name 4: the world loads again", false, again.Detail); yield break; }
                var field = new Outcome();
                yield return RunaField(field);
                if (!field.Ok) yield break;
                p = Player(0);
                yield return RunaWait(() => RundLive("nm-gate") != null && RundLive("nm-lamp") != null, 30f, "the named things after the reload");
                yield return Wait(2f);
                Check("name 4: after a save and reload both have their names",
                    NameOfRecord("nm-gate") == "Main gate" && NameOfRecord("nm-lamp") == "Porch light",
                    $"gate '{NameOfRecord("nm-gate")}', lamp '{NameOfRecord("nm-lamp")}'");

                Screen.SetResolution(1280, 720, screen.mode);
                yield return Wait(2f);
                yield return NameOpen(p, "nm-gate", aims["nm-gate"]);
                NameRowIs(p, "name 5: at 1280 x 720", "Main gate", true);
                Check("name 5: the row is in view once the cursor is on it", KitProbe.Focus(p, NameRowLabel) && KitProbe.InView(p, NameRowLabel), Rows(p));
                yield return Wait(0.5f);
                yield return Shot("rund-name-window");
            }
            finally
            {
                KitProbe.ForcePad(null);
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
            }
            yield return EndCamera();
            _rundDone = true;
        }

        private string NameOfRecord(string id) => RunaRecords().FirstOrDefault(r => r.Id == id)?.Label;

        private IEnumerator NameLook(ModPlayer p, Vector3 aim) => RundCamera(p, aim + new Vector3(0f, 3f, 4f), aim, "name");

        private IEnumerator NameOpen(ModPlayer p, string id, Vector3 aim)
        {
            yield return NameLook(p, aim);
            yield return Wait(0.6f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            Check($"name: the window of {id} opens", KitProbe.Window(p) != null, RundTitle(p));
        }

        // The row is there, above Delete with at most "For scripts" between them, and never the first one.
        private void NameRowIs(ModPlayer p, string what, string value, bool enabled)
        {
            var rows = KitProbe.Rows(p).Where(r => r.Kind != "note" && r.Kind != "info").ToList();
            int name = rows.FindIndex(r => r.Label == NameRowLabel);
            int after = name + 1;
            if (after < rows.Count && rows[after].Label == ScriptText.RowLabel && rows[after].Kind == "submenu") after++;
            Check($"{what}: the Name row has '{value}', is not first and stands before Delete",
                name > 0 && (rows[name].Value ?? "") == value && rows[name].Enabled == enabled && after < rows.Count && rows[after].Label == "Delete",
                Rows(p));
        }
    }
}
