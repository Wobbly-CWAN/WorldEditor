// Colours: what's on the renderer, in the file and in the window.
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>The name of the texture the renderer's block puts on the piece; null when it has none.</summary>
        private static string Painted(ModWorldObject o) => BlockTexture(o, "_MainTexture");

        private static string BlockTexture(ModWorldObject o, string property)
        {
            if (o == null || !o.IsValid) return null;
            var block = new MaterialPropertyBlock();
            o.GameObject.GetComponent<MeshRenderer>().GetPropertyBlock(block, 0);
            var texture = block.GetTexture(property);
            return texture != null ? texture.name : null;
        }

        /// <summary>Painted with these colours ("" for a part's own).</summary>
        private static bool Is(ModWorldObject o, string colour, string colour2 = "") => Painted(o)?.EndsWith("|" + colour + "|" + colour2) == true;

        private static int Textures() => Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name.StartsWith("MapOverlay colour"));

        /// <summary>The file's records with this first colour, as written.</summary>
        private string[] Coloured(string colour)
        {
            _store.Flush();
            return Regex.Matches(FileText(), @"\{[^{}]*\}").Cast<Match>().Select(m => m.Value)
                .Where(r => Regex.IsMatch(r, "\"colour\"\\s*:\\s*\"" + colour + "\"")).ToArray();
        }

        private static KitProbeRow Row(ModPlayer p, string label) => KitProbe.Rows(p).FirstOrDefault(r => r.Label == label);

        private static OverlayChange Listed(string colour) => Overlay.Changes.FirstOrDefault(c => c.Look.Colour == colour);

        private IEnumerator SecondCouchLoaded()
        {
            if (Couch2() == null) yield return Travel(Couch2At.x, Couch2At.z, () => LandingAt(Couch2()), new Outcome());
        }

        private IEnumerator Looks()
        {
            var reached = new Outcome();
            yield return GoHome(reached);
            foreach (var c in Overlay.Changes.ToList()) Overlay.ResetLook(c);
            yield return Wait(1f);
            Check("looks: with the colours cleared the three fixed records remain", Overlay.Changes.Count == 3 && Overlay.Changes.All(c => c.Fixed && !c.Look.Any), Statuses());

            // ---- 1. only a colour, on a loose piece; the first grab replaces the object ----
            yield return SecondCouchLoaded();
            var b = Couch2();
            if (b == null) { Check("looks: the second couch is there", false); yield break; }
            bool loosened = Overlay.Loosen(b), green = Overlay.SetColour(b, 1, "green");
            yield return Wait(1f);
            var records = Coloured("green");
            Check("looks: a loose couch with only a colour has no physics, pos or rot in its record, and isn't kinematic",
                loosened && green && records.Length == 1 && !records[0].Contains("\"physics\"") && !records[0].Contains("\"pos\"") && !records[0].Contains("\"rot\"")
                    && !Body(b).isKinematic && FileHas(3, 2, 0),
                $"loosen {loosened}, colour {green}, kinematic {Body(b).isKinematic}, {Records()}; {string.Join(" ", records)}");
            var stand = Stand(b.GameObject, 0f);
            if (stand == null) { Check("looks: there is a free place to grab the green couch from", false); yield break; }
            yield return Place(stand.Value, Box(b.GameObject).center);
            var old = b;
            var body = LocalPc().GetPlayerCharacter().GetPlayerBody();
            ForceGrab(body.GetLeftHand(), b.GameObject);
            ForceGrab(body.GetRightHand(), b.GameObject);
            int bare = 0;
            bool held = true;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 2f)
            {
                yield return null;
                if (!old.IsValid && !Is(Couch2(), "green")) bare++;
                if (held && Time.realtimeSinceStartup - t0 >= 1f)
                {
                    body.GetLeftHand().ForceUngrab();
                    body.GetRightHand().ForceUngrab();
                    held = false;
                }
            }
            b = Couch2();
            Check("looks: the grab replaced the couch, and the new one is green", b != null && b != old && Is(b, "green"),
                $"there {b != null}, replaced {b != old}, painted '{Painted(b) ?? "-"}'");
            Info($"[looks] frames without its colour after the replacement: {bare}");
            if (b == null) yield break;
            Face(0, Box(b.GameObject).center);
            yield return Wait(1f);
            yield return Shot("green-couch");

            // ---- 2. pushed, it stays; after a reload it's back in its own place, still green ----
            var push = FreeShift(b.GameObject, 1f);
            if (push == null) { Check("looks: there is room to push the green couch 1 m", false); yield break; }
            var rb = Body(b);
            var to = b.GameObject.transform.position + push.Value + Vector3.up * 0.05f;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            b.GameObject.transform.position = to;
            rb.position = to;
            rb.WakeUp();
            yield return Wait(3f);
            var drift = b.IsValid ? b.GameObject.transform.position - to : Vector3.one * 99f;
            drift.y = 0f;
            Check("looks: the loose green couch stays where it was pushed", drift.magnitude < 0.5f, $"{drift.magnitude:F2} m from there");
            yield return LeaveAndReturn(reached);
            if (!reached.Ok) { Check("looks: the area is reached again", false, reached.Detail); yield break; }
            yield return SecondCouchLoaded();
            yield return Wait(3f);
            b = Couch2();
            float off = b != null ? Vector3.Distance(b.GameObject.transform.position, Couch2At) : -1f;
            Check("looks: after an area reload it's back in its own place, loose, green, and reads applied",
                b != null && off <= 0.2f && !b.IsFixed && !Body(b).isKinematic && Is(b, "green") && Listed("green")?.Status == OverlayStatus.Applied,
                b == null ? "not found" : $"off {off:F3} m, fixed {b.IsFixed}, kinematic {Body(b).isKinematic}, painted '{Painted(b) ?? "-"}'; {Statuses()}");

            // ---- 3. delete and put back the red couch ----
            if (Couch() == null || Drawers() == null) yield return GoHome(reached);
            var a = Couch();
            if (a == null || Drawers() == null) { Check("looks: the couch and the drawers are there", false); yield break; }
            var away = Stand(Drawers().GameObject, 0f);
            float room = away != null ? GroundDistance(a.GameObject, away.Value + Vector3.up * HipsUp, out _) : -1f;
            if (room < 2f) { Check("looks: there is a place to stand 2 m from the couch", false, $"{room:F1} m"); yield break; }
            yield return Place(away.Value, Box(a.GameObject).center);
            bool red = Overlay.SetColour(a, 1, "red"), deleted = Overlay.Delete(a);
            yield return Wait(1f);
            records = Coloured("red");
            Check("looks: a deleted couch keeps its colour in the record", red && deleted && records.Length == 1 && records[0].Contains("\"deleted\""),
                $"colour {red}, delete {deleted}; {string.Join(" ", records)}");
            var change = Listed("red");
            if (change == null) { Check("looks: the deleted couch is listed", false, Statuses()); yield break; }
            Overlay.Restore(change);
            yield return WaitFor(() => Couch() != null && !Overlay.Changes.Any(c => c.Deleted), 25f);
            yield return Wait(3f);
            a = Couch();
            records = Coloured("red");
            Check("looks: put back it's red and loose, with one record that isn't a deletion",
                a != null && Is(a, "red") && !a.IsFixed && records.Length == 1 && !records[0].Contains("\"deleted\""),
                $"there {a != null}, painted '{Painted(a) ?? "-"}', fixed {a?.IsFixed}; {string.Join(" ", records)}");
            if (a == null) yield break;

            // ---- 4. let loose keeps the colour ----
            bool fixedIt = Overlay.Fix(a);
            yield return Wait(1f);
            change = Listed("red");
            if (change == null) { Check("looks: the red couch is listed", false, Statuses()); yield break; }
            bool wasFixed = change.Fixed;
            Overlay.Restore(change);
            yield return Wait(1f);
            Check("looks: let loose it stays red and listed", fixedIt && wasFixed && a.IsValid && !a.IsFixed && Is(a, "red") && Listed("red") != null && !Listed("red").Fixed,
                $"fix {fixedIt}, read fixed {wasFixed}, now {a.IsFixed}, painted '{Painted(a) ?? "-"}'; {Statuses()}");

            yield return LooksWindow();
            yield return LooksCleanUp();
        }

        private IEnumerator LooksWindow()
        {
            var p = Player(0);
            var a = Couch();
            if (p == null || a == null) { Check("looks: player 1 and the couch are there for the window", false); yield break; }
            Overlay.ResetLook(a);
            var stand = PointingStand(a.GameObject);
            if (stand != null) yield return Place(stand.Value, Box(a.GameObject).center);
            Face(0, Box(a.GameObject).center);
            FurnitureWindow.Open(p, a);
            yield return Wait(1f);
            if (KitProbe.Window(p) == null) { Check("looks: the window opens", false); yield break; }
            KitProbe.Focus(p, "Colour");
            yield return Wait(0.3f);
            KitProbe.Move(p, "Colour", 1);
            yield return Wait(0.8f);
            var row = Row(p, "Colour");
            Check("looks: one step right from Original is White on the row, the piece and in the file, and the cursor stays",
                row != null && row.Value == "White" && row.Focused && Is(a, "white") && Coloured("white").Length == 1,
                $"painted '{Painted(a) ?? "-"}'; {Rows(p)}; focused {row?.Focused}");
            KitProbe.Move(p, "Colour", -1);
            yield return Wait(0.5f);
            KitProbe.Move(p, "Colour", -1);
            yield return Wait(0.8f);
            Check("looks: two steps left wrap round to Pink", Row(p, "Colour")?.Value == "Pink" && Is(a, "pink"), Rows(p));
            KitProbe.Press(p, "Colour");
            yield return Wait(0.8f);
            int depth = KitProbe.Depth(p);
            yield return Shot("colour-list");
            bool picked = KitProbe.Press(p, "Red");
            yield return Wait(0.8f);
            Check("looks: a press opens the list of colours, and picking Red sets it and goes back",
                depth == 2 && picked && KitProbe.Depth(p) == 1 && Is(a, "red") && Row(p, "Colour")?.Value == "Red",
                $"depth {depth} then {KitProbe.Depth(p)}, picked {picked}; {Rows(p)}");
            Check("looks: the window's labels fit", Fit(KitProbe.Rows(p)), Fits(KitProbe.Rows(p)));
            yield return Shot("window-colour");
            KitProbe.Focus(p, "Original look");
            yield return Wait(0.3f);
            KitProbe.Press(p, "Original look");
            yield return Wait(0.8f);
            row = Row(p, "Original look");
            Check("looks: 'Original look' clears the colour; the row is greyed and keeps the cursor",
                Painted(a) == null && row != null && !row.Enabled && row.Focused, $"painted '{Painted(a) ?? "-"}', enabled {row?.Enabled}, focused {row?.Focused}");
            KitProbe.Press(p, "Original look");
            yield return Wait(0.8f);
            Check("looks: a second press does nothing", a.IsValid && KitProbe.Window(p) != null, $"couch there {a.IsValid}; {Rows(p)}");
            KitProbe.Window(p)?.Close();

            Overlay.SetColour(a, 1, "red");
            yield return Wait(1f);

            a = Couch();
            if (a == null) { Check("looks: the couch is there for the cycling", false); yield break; }
            FurnitureWindow.Open(p, a);
            yield return Wait(1f);
            for (int i = 0; i < 13; i++)
            {
                KitProbe.Move(p, "Colour", 1);
                yield return Wait(0.3f);
            }
            KitProbe.Window(p)?.Close();
            yield return Wait(12f);
            int used = new[] { Couch(), Couch2(), Lamp() }.Select(Painted).Where(n => n != null).Distinct().Count();
            Check("looks: after going through every colour only the textures in use are left", Textures() <= used, $"{Textures()} texture(s), {used} look(s) in use");
        }

        private IEnumerator LooksCleanUp()
        {
            var p = Player(0);
            if (p != null) KitProbe.Window(p)?.Close();
            foreach (var c in Overlay.Changes.ToList()) Overlay.ResetLook(c);
            yield return SecondCouchLoaded();
            PutBackAt(Couch2(), "second couch");
            if (Couch() == null || Lamp() == null) yield return GoHome(new Outcome());
            PutBackAt(Couch(), "couch");
            PutBackAt(Lamp(), "lamp");
            yield return Wait(1f);
            _store.Flush();
            Check("looks: cleaned up, three fixed records without a colour",
                Overlay.Changes.Count == 3 && Overlay.Changes.All(c => c.Fixed && !c.Look.Any) && FileHas(3, 3, 0) && !FileText().Contains("\"colour"),
                $"{Records()}; {Statuses()}");
        }

        private void PutBackAt(ModWorldObject o, string name)
        {
            var saved = _saved.FirstOrDefault(s => s.Name == name);
            if (o == null || saved == null) { Info($"[looks] the {name} isn't there to put back"); return; }
            o.Fix(saved.Position, saved.Rotation);
            Overlay.Fix(o);
        }
    }
}
