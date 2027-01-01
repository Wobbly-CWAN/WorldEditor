// s:light, version 0.4.0: a ceiling lamp's own light colour and brightness. Three lamps beside each other: one with its own
// colour, one at half brightness, one as an older map has it, which must be lit as before. The window's rows and third tab,
// undo, and a world reload. One picture of the three at night at 1280 x 720, "rund-light-lamps".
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
        private IEnumerator RundLightSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("light", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var screen = (w: Screen.width, h: Screen.height, mode: Screen.fullScreenMode);
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            try
            {
                var records = new StringBuilder();
                var middle = OnGround(_field + new Vector3(0f, 0f, -18f)) + Vector3.up * 0.05f;
                var places = new[] { "lt-own", "lt-half", "lt-old" }.Select((id, i) => (id, top: middle + new Vector3((i - 1) * 6f, 0f, 0f))).ToArray();
                foreach (var (id, top) in places)
                {
                    RundFloorLine(records, "floor-" + id, top);
                    LampLine(records, id, Shapes.LampDome, top + Vector3.up * 3.2f);
                    records.Length--;
                    records.Append(id == "lt-own" ? ",\"light\":{\"colour\":\"blue\"}}" : id == "lt-half" ? ",\"light\":{\"brightness\":0.5}}" : "}");
                }
                var ready = new Outcome();
                yield return RundPlant("light", records, ready);
                if (!ready.Ok) yield break;
                yield return SetHour(LampNight);
                var eye = middle + new Vector3(0f, 4.5f, 11f);
                yield return RundCamera(p, eye, middle + Vector3.up * 1.5f, "light");
                yield return Wait(2f);
                LightIs("light 1: its own colour", "lt-own", "blue", 1f);
                LightIs("light 1: half brightness", "lt-half", null, 0.5f);
                LightIs("light 1: an older map's lamp, as before", "lt-old", null, 1f);
                _store.Flush();
                Check("light 1: an older map's lamp has nothing new in its line", !RunaRecord("lt-old").Contains("\"light\""), RunaRecord("lt-old"));

                Screen.SetResolution(1280, 720, screen.mode);
                yield return Wait(2f);
                yield return RundCamera(p, eye, middle + Vector3.up * 1.5f, "light, the picture");
                yield return Wait(1f);
                yield return Shot("rund-light-lamps");

                // The window on the one with nothing of its own.
                var aim = Box(RundLive("lt-old").GameObject).center;
                yield return LightOpen(p, aim);
                Check("light 2: the window has both rows, in view",
                    KitProbe.Focus(p, "Light colour") && KitProbe.InView(p, "Light colour") && KitProbe.Focus(p, "Brightness") && KitProbe.InView(p, "Brightness"), Rows(p));
                int steps = Overlay.UndoCount(p);
                Check("light 2: the slider is taken", KitProbe.Slide(p, "Brightness", 1.5f), Rows(p));
                yield return Wait(1f);
                LightIs("light 2: brightness from the slider", "lt-old", null, 1.5f);
                Check("light 2: the row opens the colour window", KitProbe.Press(p, "Light colour"), Rows(p));
                yield return Wait(1f);
                Check("light 2: on its third tab", KitProbe.Tab(p) == 2, $"tab {KitProbe.Tab(p)}, {Rows(p)}");
                Check("light 2: a swatch is taken", KitProbe.Swatch(p, "all", Colours.Swatches.ToList().IndexOf(RunbRed), true), Rows(p));
                yield return Wait(1f);
                LightIs("light 2: the colour from the swatch", "lt-old", RunbRed, 1.5f);
                KitProbe.Window(p)?.Close();   // the colour window leads back to the Change window
                yield return Wait(1f);
                KitProbe.Window(p)?.Close();
                yield return Wait(1f);
                yield return Tap(p, ModFlyButton.Undo);
                yield return Wait(1f);
                LightIs("light 3: undo takes the colour back", "lt-old", null, 1.5f);
                int after = Overlay.UndoCount(p);
                yield return Tap(p, ModFlyButton.Undo);
                yield return Wait(1f);
                LightIs("light 3: another undo takes the brightness back", "lt-old", null, 1f);
                Check("light 3: the colour and the brightness were steps of their own", after > steps && Overlay.UndoCount(p) == steps,
                    $"{steps} steps before, {after} after one undo, {Overlay.UndoCount(p)} after two");
                for (int i = 0; i < 2; i++)
                {
                    yield return Tap(p, ModFlyButton.Redo);
                    yield return Wait(1f);
                }
                LightIs("light 3: redo brings both back", "lt-old", RunbRed, 1.5f);

                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(1f);
                _store.Flush();
                var again = new Outcome();
                yield return RundWorldAgain(again);
                if (!again.Ok) { Check("light 4: the world loads again", false, again.Detail); yield break; }
                var field = new Outcome();
                yield return RunaField(field);
                if (!field.Ok) yield break;
                yield return RunaWait(() => places.All(x => RundLive(x.id) != null), 30f, "the lamps after the reload");
                yield return Wait(2f);
                LightIs("light 4: after a reload, its own colour", "lt-own", "blue", 1f);
                LightIs("light 4: after a reload, half brightness", "lt-half", null, 0.5f);
                LightIs("light 4: after a reload, the colour from the window", "lt-old", RunbRed, 1.5f);
            }
            finally
            {
                KitProbe.Window(Player(0))?.Close();
                Screen.SetResolution(screen.w, screen.h, screen.mode);
            }
            yield return SetHour(LampDay);
            yield return EndCamera();
            _rundDone = true;
        }

        // The record has these, and the lamp's light is what they say: without a colour, half warm white and half the
        // shade's, as before 0.4.0.
        private void LightIs(string what, string id, string colour, float brightness)
        {
            var record = RunaRecords().FirstOrDefault(r => r.Id == id);
            var light = LampLight(id);
            if (record == null || light == null) { Check(what, false, record == null ? "no record" : "no light"); return; }
            var want = colour == null ? null : (Color?)LightRgb(Colours.Rgb(colour));
            if (want == null)
            {
                var shade = LightRgb(Colours.Rgb(record.Colour ?? Shapes.Find(record.Key).Colour));
                float most = Mathf.Max(shade.r, shade.g, shade.b);
                want = (LightRgb(0xFFECC8) + shade * (1f / most)) * 0.5f;
            }
            var has = light.color;
            float strength = LampRules.Strength(record.Key) * brightness;
            bool same = record.LightColour == colour && (record.Brightness ?? 1f) == brightness
                && Mathf.Abs(has.r - want.Value.r) < 0.01f && Mathf.Abs(has.g - want.Value.g) < 0.01f && Mathf.Abs(has.b - want.Value.b) < 0.01f
                && light.enabled && Mathf.Abs(light.intensity - strength) < 0.01f;
            Check(what, same, $"record '{record.LightColour}' {record.Brightness}, light {has} {light.intensity:F2}, wanted {want.Value} {strength:F2}");
        }

        private static Color LightRgb(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private IEnumerator LightOpen(ModPlayer p, Vector3 aim)
        {
            yield return RundCamera(p, aim + new Vector3(0f, 1f, 4f), aim, "light");
            yield return Wait(0.6f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            Check("light: the Change window opens", KitProbe.Window(p) != null, RundTitle(p));
        }
    }
}
