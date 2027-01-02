// What a button is linked to: the lines and outlines on what's pointed at or held, and link mode, in which clicks link and
// unlink. The links themselves are MapOverlay's.
using System.Collections.Generic;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class Linking
    {
        private const float Range = 30f;   // how far away a thing can be linked
        private const float LookEvery = 0.1f, ReadEvery = 0.5f, HeldReadEvery = 0.1f, Moved = 0.05f, Turned = 2f;
        private const int Outlines = 8;   // each mesh is drawn about 50 times

        internal struct End
        {
            internal string Id;
            internal ModWorldObject Thing;
            internal Vector3 Centre, Away;   // the middle of its box from its pivot, and where it is without its object
        }

        internal sealed class State
        {
            internal string Button;   // link mode: its record id; null: not linking
            internal string Aimed;
            internal bool? Offer;
            internal string Title;
            internal float LookAt;
            // What the lines were made for.
            internal ModWorldObject Of;
            internal string Id;
            internal object Records;
            internal int Version;
            internal bool Refused;
            internal float ReadAt;
            internal Vector3 At;
            internal Quaternion Turned;
            internal End? Own;
            internal readonly List<End> Ends = new List<End>();
            internal readonly List<ModWorldObject> Outlined = new List<ModWorldObject>();
            internal readonly List<Vector3> Points = new List<Vector3>();
        }

        private static readonly ModHint[] LinkHints = Hints(LinkText.Row), UnlinkHints = Hints(LinkText.Unlink), NoHints = Hints(null);

        private static ModHint[] Hints(string use)
        {
            var hints = new List<ModHint>();
            if (use != null) hints.Add(new ModHint(ModFlyButton.Use, use));
            hints.Add(new ModHint(ModFlyButton.FlyDown, ""));
            hints.Add(new ModHint(ModFlyButton.FlyUp, "Down, up"));
            hints.Add(new ModHint(ModFlyButton.Undo, ""));
            hints.Add(new ModHint(ModFlyButton.Redo, "Undo, redo"));
            hints.Add(new ModHint(ModFlyButton.Back, LinkText.Done));
            return hints.ToArray();
        }

        internal static bool Busy(BuildMode.Session s) => s.Link.Button != null;

        internal static void Drop(BuildMode.Session s) => s.Link = new State();

        private static bool Presser(string id) => Overlay.KindOf(id) is SwitchKind k && k.Presses != MapOverlay.Presses.None;

        /// <summary>From the row in a button's window.</summary>
        internal static void Start(ModPlayer p, string id)
        {
            var s = BuildMode.SessionOf(p);
            if (s == null || s.Held != null || s.Taking || s.Next != null || !Overlay.CanEdit || !Presser(id)) return;
            Drop(s);
            s.Link.Button = id;
            s.Wanted = null;
            s.LetGo = Time.unscaledTime;   // the press on the row mustn't click
        }

        /// <summary>One frame of link mode; false when the player isn't in it.</summary>
        internal static bool Step(BuildMode.Session s)
        {
            if (!Busy(s)) return false;
            var camera = s.Camera;
            float now = Time.unscaledTime;
            if (camera.AtRange) BuildMode.Say(s.Player, BuildMode.LeashLine);
            if (!Presser(s.Link.Button))
            {
                Drop(s);
                s.LetGo = now;
                BuildMode.Say(s.Player, BuildMode.GoneLine);
                return true;
            }
            bool soon = BuildModeMod.Presses.TooSoon(s.LetGo, now);
            if (!soon && camera.Pressed(ModFlyButton.Back))
            {
                Drop(s);
                s.LetGo = now;   // that press mustn't leave Build Mode
                return true;
            }
            if (camera.Pressed(ModFlyButton.Undo)) BuildMode.TakeBack(s, true);
            else if (camera.Pressed(ModFlyButton.Redo)) BuildMode.TakeBack(s, false);
            if (!Presser(s.Link.Button))   // the undo took the button with it
            {
                Drop(s);
                s.LetGo = now;
                return true;
            }
            var link = s.Link;
            Look(s, now);
            if (!soon && camera.Pressed(ModFlyButton.Use) && link.Offer != null)
            {
                var list = LinkRules.Toggle(Overlay.Links(link.Button), link.Aimed, Overlay.Alive);
                if (list == null) BuildMode.Say(s.Player, LinkText.Full);
                else if (!Overlay.SetLinks(link.Button, list, s.Player)) BuildMode.Say(s.Player, BuildMode.CantLine);
                link.LookAt = 0f;
                Look(s, now);   // the word changes in this frame
            }
            Show(s, Overlay.LinkThing(link.Button), link.Button, link.Offer != null ? Overlay.LinkThing(link.Aimed) : null, null);
            ModHints.Set(Plugin.Instance, s.Player, link.Title, link.Offer == null ? NoHints : link.Offer.Value ? LinkHints : UnlinkHints, true);
            return true;
        }

        private static bool Linked(string button, string id) => Overlay.Links(button) is string[] links && System.Array.IndexOf(links, id) >= 0;

        private static bool Fits(string button, string id) => id != null && id != button && (Overlay.CanLink(button, id) || Linked(button, id));

        private static void Look(BuildMode.Session s, float now)
        {
            var link = s.Link;
            var aim = s.Camera.Aim;
            var hit = ModWorldObjects.At(aim, Range);
            string id = hit == null ? null : Overlay.LinkId(hit);
            if (Fits(link.Button, id))
            {
                Aimed(link, id, hit);
                return;
            }
            if (now < link.LookAt) return;
            link.LookAt = now + LookEvery;
            // An open door has slid away from the view: the shut door's box counts too.
            float solid = ModWorldObjects.Surface(aim, Range, out var point, out _) ? Vector3.Distance(aim.origin, point) : Range;
            string found = Overlay.LinkAimed(link.Button, aim.origin, aim.direction, Range, solid);
            ModWorldObject thing = null;
            if (found == null)
                foreach (var ray in Aim.Around(aim))
                {
                    var o = ModWorldObjects.At(ray, Range);
                    string other = o == null ? null : Overlay.LinkId(o);
                    if (!Fits(link.Button, other) || found != null && other != link.Aimed) continue;
                    found = other;
                    thing = o;
                    if (other == link.Aimed) break;
                }
            if (found != null)
            {
                Aimed(link, found, thing ?? Overlay.LinkThing(found));
                return;
            }
            link.Aimed = null;
            link.Title = LinkText.Title(hit == null || id == link.Button ? null : Overlay.NameOf(hit), false, false,
                id == null ? null : Overlay.WhyNotSwitched(id), out link.Offer);
        }

        private static void Aimed(State link, string id, ModWorldObject thing)
        {
            link.Aimed = id;
            string name = Overlay.LinkName(id) ?? (thing != null ? Overlay.NameOf(thing) : "");
            link.Title = LinkText.Title(name, Linked(link.Button, id), Overlay.CanLink(link.Button, id), Overlay.WhyNotSwitched(id), out link.Offer);
        }

        /// <summary>
        /// The one place that outlines and draws: what's shown (null: the thing of <paramref name="id"/> is away, or nothing is),
        /// with a line to each thing it's linked with. <paramref name="extra"/> is outlined too.
        /// </summary>
        internal static void Show(BuildMode.Session s, ModWorldObject shown, string id, ModWorldObject extra, Color? band, bool refused = false)
        {
            var link = s.Link;
            if (shown != null && !shown.IsValid) shown = null;
            if (shown == null && id == null)
            {
                link.Of = null;
                link.Id = null;
                link.Ends.Clear();
                ModWorldObjects.Highlight(s.Player, null);
                return;
            }
            bool held = shown != null && s.Held == shown;
            var records = Overlay.RecordsOf(out int version);
            float now = Time.unscaledTime;
            bool again = link.Of != shown || link.Id != id || link.Records != records || link.Version != version || link.Refused != refused
                || now - link.ReadAt >= ReadEvery;   // what's streamed in or out
            if (!again && held && now - link.ReadAt >= HeldReadEvery)
            {
                var t = shown.GameObject.transform;
                again = (t.position - link.At).sqrMagnitude > Moved * Moved || Quaternion.Angle(t.rotation, link.Turned) > Turned;
            }
            if (again)
            {
                (link.Of, link.Id, link.Records, link.Version, link.Refused, link.ReadAt) = (shown, id, records, version, refused, now);
                Read(link, shown, id, held, refused);
            }

            int outlined = Mathf.Min(Outlines, link.Ends.Count);
            if (link.Ends.Count == 0 && extra == null)
            {
                if (band is Color colour && shown != null)
                {
                    s.Slots.One[0] = shown;
                    ModWorldObjects.Highlight(s.Player, s.Slots.One, colour);
                }
                else ModWorldObjects.Highlight(s.Player, shown);
            }
            else
            {
                link.Outlined.Clear();
                if (shown != null) link.Outlined.Add(shown);
                for (int i = 0; i < outlined; i++)
                    if (link.Ends[i].Thing is ModWorldObject o && o.IsValid && !link.Outlined.Contains(o)) link.Outlined.Add(o);
                if (extra != null && extra.IsValid && !link.Outlined.Contains(extra)) link.Outlined.Add(extra);
                ModWorldObjects.Highlight(s.Player, link.Outlined, band);
            }
            if (link.Ends.Count == 0 || !(link.Own is End own)) return;
            link.Points.Clear();
            foreach (var end in link.Ends) link.Points.Add(Place(end));
            LinkLines.Draw(s.Player, Place(own), link.Points);
        }

        private static void Read(State link, ModWorldObject shown, string id, bool held, bool refused)
        {
            link.Ends.Clear();
            if (shown != null)
            {
                var at = shown.GameObject.transform;
                link.At = at.position;
                link.Turned = at.rotation;
            }
            string own = id ?? Overlay.LinkId(shown);
            IReadOnlyList<string> ids = Overlay.LinkedTo(own);
            // What the put-down will link.
            if (held && ids.Count == 0 && !refused) ids = Overlay.Suggestion(shown, link.At, link.Turned);
            link.Own = ids.Count == 0 ? null : EndOf(own, shown ?? Overlay.LinkThing(own));
            foreach (var other in ids)
                if (EndOf(other, Overlay.LinkThing(other)) is End end) link.Ends.Add(end);
        }

        // Null when the thing is neither there nor in the file.
        private static End? EndOf(string id, ModWorldObject thing)
        {
            var away = id == null ? null : Overlay.LinkEnd(id);
            if (thing != null && !thing.IsValid) thing = null;
            if (thing == null && away == null) return null;
            return new End { Id = id, Thing = thing, Centre = thing == null ? default : Overlay.LinkMiddle(thing), Away = away ?? default };
        }

        // With the live thing, in a hand too.
        private static Vector3 Place(End end)
        {
            if (end.Thing == null || !end.Thing.IsValid) return end.Away;
            var t = end.Thing.GameObject.transform;
            return t.position + t.rotation * end.Centre;
        }

        /// <summary>The first row of a button's window.</summary>
        internal static void Row(MenuPage page, ModWorldObject o)
        {
            string id = Overlay.LinkId(o);
            if (id == null || !Presser(id)) return;
            var player = page.Player;
            var window = page.Window;
            var row = page.AddButton(LinkText.Row, BuildMenu.TabIcon("link"), () =>
            {
                if (!o.IsValid || !FurnitureWindow.KeepTyped(player)) return;
                window.Close();
                Start(player, id);
            });
            row.Value = LinkText.Things(Overlay.LiveLinks(id).Length);
        }
    }
}
