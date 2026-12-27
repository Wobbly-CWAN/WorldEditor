// Run D, things on walls, s:hung: all thirteen put on a wall by hand, one on
// the outside of a house and one on a wall of the game's; then half a minute and a character bumping into them, a save and
// load, a wall moved, a wall deleted and a house moved. Pictures rund-walls-hung-* are seen from in front, to be judged by eye:
// whether each shows its front, and how high it hangs.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int HungInARow = 4;
        private const float HungApart = 6f, HungRowsApart = 10f;

        // The record of a thing, the wall it went on, and its pose when it was put there.
        private readonly List<(string Thing, string Wall, PieceSpec Spec, Vector3 Pos, Quaternion Rot)> _hungUp =
            new List<(string, string, PieceSpec, Vector3, Quaternion)>();

        private IEnumerator RundHungSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund hung", at);
            if (!at.Ok) yield break;
            _hungUp.Clear();
            if (RunDWords.OnlyHungFix(Words))
            {
                yield return Guard("rund hung: a fence with a picture at a floor's edge", ReviewFencePicture(), 180f);
                yield return Guard("rund hung: not onto a car", ReviewNotOnCar(), 180f);
                yield return Guard("rund hung: one of the game's own on a wall", HungGamesOwn(), 600f);
                yield return EndCamera();
                _rundDone = true;
                yield break;
            }
            yield return Guard("rund hung: every wall thing onto a wall", HungLine(), 480f);
            yield return Guard("rund hung: a house and a wall of the game's", HungElsewhere(), 240f);
            yield return Guard("rund hung: bumped into, and they stay", HungBumped(), 180f);
            var again = new Outcome();
            yield return RundWorldAgain(again);
            Check("rund hung: the world loads again", again.Ok, again.Detail);
            if (again.Ok)
            {
                var back = new Outcome();
                yield return RunaField(back);
                if (back.Ok) yield return Guard("rund hung: after a load, moved and deleted", HungAfter(), 300f);
                if (back.Ok) yield return Guard("rund hung: one of the game's own on a wall", HungGamesOwn(), 600f);
                // In the field again, with nothing left of the parts before.
                var last = new Outcome();
                yield return RundOpenGround("rund hung, the review's", last);
                if (last.Ok)
                {
                    _hungUp.Clear();
                    yield return Guard("rund hung: a fence with a picture at a floor's edge", ReviewFencePicture(), 180f);
                    yield return Guard("rund hung: not onto a car", ReviewNotOnCar(), 180f);
                }
            }
            yield return EndCamera();
            _rundDone = true;
        }

        // Looks at a point of the wall's face from in front and presses; the new record joins the list.
        private IEnumerator HangOn(ModPlayer p, PieceSpec spec, string wall, Vector3 aim, Vector3 front, string what)
        {
            var ready = new Outcome();
            yield return RundHold(p, spec.Key, ready);
            if (!ready.Ok) yield break;
            yield return WallView(p, aim, aim + front * 7f + Vector3.up);
            Info($"[rund] hung: {what}, outline {RundOutline(p)}, '{RundTitle(p)}'");
            Check($"{what}: green", RundOutline(p) == "green", $"outline {RundOutline(p)}, '{RundTitle(p)}'");
            Check($"{what}: the hand is on the wall", RundHandOnWall(p));
            var made = new List<string>();
            yield return WallPress(p, made, what);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            if (made.Count == 0) yield break;
            var record = RunaItem(made[0]);
            var rot = new[] { record.Rot[0], record.Rot[1], record.Rot[2], record.Rot[3] };
            float out_ = Vector3.Dot(RundPoint(Hanging.Middle(spec, record.Pos, rot).Floats()) - aim, front) - (float)spec.D / 2f;
            var back = RundPoint(Hanging.BackOf(spec, rot).Floats());
            Check($"{what}: its back is on the wall", out_ > -0.01f && out_ < 0.03f && Vector3.Angle(back, -front) < 2f,
                $"{out_:F3} m off, {Vector3.Angle(back, -front):F0} degrees askew");
            Info($"[rund] hung: {what}, its middle {Hanging.Middle(spec, record.Pos, rot).Y - (aim.y - 1.9f):F2} m up");
            _hungUp.Add((made[0], wall, spec, RundPoint(record.Pos), RundRot(record.Rot)));
        }

        private IEnumerator HungLine()
        {
            var p = Player(0);
            var things = Pieces.All.Where(s => s.Role == 'H' && Catalogue.Offered(s.Key) && ModWorldObjects.IsKnown(s.Key))
                .OrderByDescending(s => s.W * s.H).ThenBy(s => s.Key, System.StringComparer.Ordinal).ToList();
            Info($"[rund] hung: {things.Count} of 13 offered: {string.Join(", ", things.Select(s => Catalogue.Find(s.Key).Name))}");
            var start = OnGround(_field + new Vector3(-HungApart * (HungInARow - 1) / 2f, 0f, -12f));
            var spots = new List<Vector3>();
            var records = new StringBuilder();
            for (int i = 0; i < things.Count; i++)
            {
                var spot = OnGround(start + new Vector3(i % HungInARow * HungApart, 0f, -(i / HungInARow) * HungRowsApart));
                spots.Add(spot);
                // The big one gets a wall it fits on; the others one of ours as it comes.
                bool big = things[i].W > 4;
                RundLine(records, "hung-wall-" + i, "wall", spot, 0f, big ? 10f : 4f, big ? 7f : 4f, 0.25f);
            }
            // A row further on, wide enough for two side by side.
            var twice = OnGround(start + new Vector3(HungApart * 1.5f, 0f, -((things.Count - 1) / HungInARow + 1) * HungRowsApart));
            RundLine(records, "hung-wall-twice", "wall", twice, 0f, 8f, 4f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant("rund hung, the walls", records, ready);
            if (!ready.Ok) yield break;
            for (int i = 0; i < things.Count; i++)
            {
                var spec = things[i];
                string name = Catalogue.Find(spec.Key).Name, wall = "hung-wall-" + i;
                yield return HangOn(p, spec, wall, spots[i] + new Vector3(0f, 1.9f, 0.125f), Vector3.forward, $"rund hung, {name}");
                if (i % HungInARow == HungInARow - 1 || i == things.Count - 1)
                {
                    int row = i / HungInARow;
                    var middle = start + new Vector3(HungApart * (HungInARow - 1) / 2f, 2f, -row * HungRowsApart);
                    yield return WallView(p, middle, middle + new Vector3(0f, 2f, 9f));
                    yield return Shot("rund-walls-hung-" + (row + 1));
                }
            }
            Info($"[rund] hung: {_hungUp.Count} of {things.Count} went onto a wall");
            yield return HungTwice(p, twice);
        }

        // After a put-down the next one is in the hand and the view meets the one just hung: pressed again without
        // looking elsewhere, it goes beside it, on the wall.
        private IEnumerator HungTwice(ModPlayer p, Vector3 spot)
        {
            var kit = Pieces.Find("951449c3b12847f4b951869e3c1b9603");     // the First Aid Kit, 0.75 x 0.75
            var ready = new Outcome();
            yield return RundHold(p, kit.Key, ready);
            if (!ready.Ok) yield break;
            var aim = spot + new Vector3(0f, 1.9f, 0.125f);
            yield return WallView(p, aim, aim + Vector3.forward * 7f + Vector3.up);
            var made = new List<string>();
            yield return WallPress(p, made, "rund hung, the first of two");
            Info($"[rund] hung: the second, outline {RundOutline(p)}, '{RundTitle(p)}'");
            yield return WallPress(p, made, "rund hung, the second without moving the view");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            if (made.Count < 2) yield break;
            var wall = RundLive("hung-wall-twice");
            int on = wall == null ? -1 : Overlay.HungCount(wall);
            var a = RunaItem(made[0]);
            var b = RunaItem(made[1]);
            var apart = RundPoint(Hanging.Middle(kit, b.Pos, b.Rot).Floats()) - RundPoint(Hanging.Middle(kit, a.Pos, a.Rot).Floats());
            Check("rund hung: the second hangs on the wall, beside the first", on == 2
                && (Mathf.Abs(apart.x) > (float)kit.W - 0.01f || Mathf.Abs(apart.y) > (float)kit.H - 0.01f),
                $"{on} on the wall, {apart.x:F2} along and {apart.y:F2} up from the first");
            yield return Shot("rund-walls-hung-twice");
        }

        // Records added to what's there: RundPlant writes an empty list and its own, which would take away all that hangs.
        private IEnumerator HungPlant(string tag, StringBuilder records, string[] ids, Outcome result)
        {
            _store.Flush();
            result.Ok = UseFile(WithRecords(FileText(), records));
            var all = ids.Concat(_hungUp.SelectMany(h => new[] { h.Thing, h.Wall })).Distinct().ToList();
            var got = new Outcome();
            yield return RunaWait(() => all.All(id => RundLive(id) != null), 60f, "the planted parts", got);
            yield return Wait(1f);
            result.Ok = result.Ok && got.Ok;
            if (!result.Ok) Check($"{tag}: the planted parts stand", false, $"{all.Count(id => RundLive(id) != null)} of {all.Count}");
        }

        // One on the outside of a house, and one on a wall of the game's own that was put there.
        private IEnumerator HungElsewhere()
        {
            var p = Player(0);
            var kit = Pieces.Find("951449c3b12847f4b951869e3c1b9603");     // the First Aid Kit
            var picture = Pieces.Find("b874051a86483624aa7c8549b632ff8c");   // Story Counter 1
            var old = Pieces.Find("f5dda11dcdc220a4581375163cc7d219");       // Old Plain Wall
            var c = OnGround(_field + new Vector3(14f, 0f, 6f)) + Vector3.up * 0.25f;
            var records = new StringBuilder();
            RundFloorLine(records, "hung-floor", c);
            RundLine(records, "hung-house-wall", "wall", c + new Vector3(0f, 0f, 2f), 0f, 4f, 4f, 0.25f);
            var outside = OnGround(_field + new Vector3(-16f, 0f, 6f));
            PieceLine(records, "hung-old-wall", old, outside);
            var ready = new Outcome();
            yield return HungPlant("rund hung, a house", records, new[] { "hung-floor", "hung-house-wall", "hung-old-wall" }, ready);
            if (!ready.Ok) yield break;
            yield return HangOn(p, picture, "hung-house-wall", c + new Vector3(0f, 1.9f, 2.125f), Vector3.forward, "rund hung, outside a house");
            yield return HangOn(p, kit, "hung-old-wall", outside + new Vector3(0f, 1.9f, (float)old.D / 2f), Vector3.forward, "rund hung, on a wall of the game's");
            yield return WallView(p, c + Vector3.up * 2f, c + new Vector3(6f, 4f, 10f));
            yield return Shot("rund-walls-hung-house");
        }

        private void HungStill(string when, float within)
        {
            foreach (var (thing, _, spec, pos, rot) in _hungUp)
            {
                string name = Catalogue.Find(spec.Key).Name;
                var live = RundLive(thing);
                float off = live == null ? -1f : Vector3.Distance(live.GameObject.transform.position, pos);
                float turned = live == null ? -1f : Quaternion.Angle(live.GameObject.transform.rotation, rot);
                Check($"rund hung, {name}, {when}: it is where it was hung", live != null && off < within && turned < 3f,
                    live == null ? "not there" : $"{off:F3} m, {turned:F1} degrees");
            }
        }

        private IEnumerator HungBumped()
        {
            yield return Wait(30f);
            HungStill("after half a minute", 0.02f);
            yield return DoorOnFoot();
            foreach (var (thing, _, spec, _, _) in _hungUp.ToList())
            {
                // Those whose lower edge the character can reach.
                var live = RundLive(thing);
                if (live == null) continue;
                var middle = RundPoint(Hanging.Middle(spec, RunaItem(thing).Pos, RunaItem(thing).Rot).Floats());
                var ground = OnGround(middle + Vector3.forward);
                if (middle.y - (float)spec.H / 2f - ground.y > 1.8f) continue;
                yield return StandUp(LocalPc(), ground + Vector3.forward * 1.5f, ground);
                float nearest = float.MaxValue;
                yield return WalkTowards(ground - Vector3.forward, 2f, () =>
                {
                    nearest = Mathf.Min(nearest, Flat2(LocalPc().GetPlayerTransform().position, middle));
                    return false;
                }, 0f);
                string name = Catalogue.Find(spec.Key).Name;
                Check($"rund hung, {name}: the character walked into it", nearest < 0.8f, $"nearest {nearest:F2} m");
            }
            yield return Wait(3f);
            HungStill("bumped into", 0.02f);
        }

        private IEnumerator HungAfter()
        {
            var p = Player(0);
            var got = new Outcome();
            yield return RunaWait(() => _hungUp.All(h => RundLive(h.Thing) != null && RundLive(h.Wall) != null), 60f, "the walls and what hangs on them", got);
            yield return Wait(3f);
            HungStill("after a load", 0.05f);
            if (!got.Ok || _hungUp.Count < 3) yield break;
            var on = new Outcome();
            yield return Begin(p, on);
            if (!on.Ok) yield break;

            // A wall goes 3 m forward: what hangs on it comes.
            var (thing, wall, _, pos, _) = _hungUp[0];
            var live = RundLive(wall);
            var record = RunaItem(wall);
            string refused = Overlay.PlaceAll(new[] { new Placing { Live = live, Pos = RundPoint(record.Pos) + new Vector3(0f, 0f, 3f),
                Rot = RundRot(record.Rot), Size = record.Size, ClearWith = true } }, "Wall put down", x => true, p);
            yield return Wait(2f);
            float came = Vector3.Distance(RundPoint(RunaItem(thing).Pos), pos + new Vector3(0f, 0f, 3f));
            Check("rund hung: a moved wall takes what hangs on it", refused == null && came < 0.02f, refused ?? $"{came:F3} m from there");

            // A wall is deleted with what's on it; one undo brings both back.
            var (second, its, _, _, _) = _hungUp[1];
            bool gone;
            gone = Overlay.Delete(RundLive(its), p, "Wall deleted");
            yield return Wait(2f);
            var ids = RunaIds();
            Check("rund hung: a deleted wall takes what hangs on it", gone && !ids.Contains(its) && !ids.Contains(second),
                $"deleted {gone}, wall {ids.Contains(its)}, thing {ids.Contains(second)}");
            string said = Overlay.Undo(p);
            yield return Wait(4f);
            ids = RunaIds();
            Check("rund hung: one undo brings both back", ids.Contains(its) && ids.Contains(second), said ?? "nothing to undo");

            // The house with the picture outside goes 8 m on.
            var house = _hungUp.FirstOrDefault(h => h.Wall == "hung-house-wall");
            if (house.Thing == null) yield break;
            var anchor = RundLive("hung-floor");
            var info = anchor == null ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            Check("rund hung: the house is taken, the picture outside with it", move != null && info.Parts.Contains(house.Thing), why ?? "");
            if (move == null) yield break;
            move.MoveTo(move.From + new Vector3(8f, 0f, 0f), 0f);
            yield return Wait(1f);
            refused = move.PutDown(x => true);
            yield return Wait(3f);
            float along = Vector3.Distance(RundPoint(RunaItem(house.Thing).Pos), house.Pos + new Vector3(8f, 0f, 0f));
            Check("rund hung: the picture moved with the house", refused == null && along < 0.02f, refused ?? $"{along:F3} m from there");
        }

        private static bool HungGameThing(ModWorldObject o) => o.IsValid && !o.IsSpawned && !o.IsScenery && !o.IsStanding && !o.IsHeld
            && Hanging.Find(o.Origin.PrefabId) != null && Overlay.CanChange(o);

        // One of the game's own loose things (its TVs) hung on a wall of ours, the wall deleted and taken back: two undo
        // steps, the wall first. They stand in houses, so the town is looked through; it can't leave its square.
        private IEnumerator HungGamesOwn()
        {
            var p = Player(0);
            ModWorldObject tv = ModWorldObjects.All.FirstOrDefault(HungGameThing);
            foreach (var step in new[] { Vector3.zero, new Vector3(250f, 0f, 0f), new Vector3(-250f, 0f, 0f), new Vector3(0f, 0f, 250f), new Vector3(0f, 0f, -250f) })
            {
                if (tv != null) break;
                var place = CouchAt + step;
                var there = new Outcome();
                yield return Travel(place.x, place.z, () => Ground(place.x, place.z), there);
                tv = ModWorldObjects.All.FirstOrDefault(HungGameThing);
            }
            Check("rund hung: one of the game's own things that hang is loaded", tv != null, "none in the town's squares looked at");
            if (tv == null) yield break;
            RundNoteGame(tv);
            string prefab = tv.Origin.PrefabId, name = Overlay.NameOf(tv);
            var spec = Hanging.Find(prefab);
            var home = tv.Origin.Position;
            // Beside it, so that the wall planted there is made.
            BuildMode.CameraOf(p)?.Stop();
            var near = new Outcome();
            yield return Travel(home.x, home.z, () => Ground(home.x, home.z), near);
            tv = ModWorldObjects.All.FirstOrDefault(o => HungGameThing(o) && o.Origin.PrefabId == prefab && Vector3.Distance(o.Origin.Position, home) < 0.05f);
            if (tv == null) { Check($"rund hung: {name} is still there from nearby", false, near.Detail); yield break; }
            var from = tv.GameObject.transform.position;
            var area = ModWorld.AreaAt(home);
            var spot = new[] { new Vector3(3f, 0f, 0f), new Vector3(-3f, 0f, 0f), new Vector3(0f, 0f, 3f), new Vector3(0f, 0f, -3f), Vector3.zero }
                .Select(off => from + off).First(at => ModWorld.AreaAt(at) == area);
            spot += Vector3.down * 0.3f;
            var records = new StringBuilder();
            RundLine(records, "hung-tv-wall", "wall", spot, 0f, 4f, 4f, 0.25f);
            RundFloorLine(records, "hung-tv-floor", spot + new Vector3(0f, 0f, -2f));   // under it: a house, for the words
            _hungUp.Clear();   // what hung elsewhere is away from here and has had its checks
            var ready = new Outcome();
            yield return HungPlant("rund hung, a wall for the game's own", records, new[] { "hung-tv-wall", "hung-tv-floor" }, ready);
            if (!ready.Ok) yield break;
            tv = ModWorldObjects.All.FirstOrDefault(o => HungGameThing(o) && o.Origin.PrefabId == prefab && Vector3.Distance(o.Origin.Position, home) < 0.05f);
            if (tv == null) { Check($"rund hung: {name} is still there", false); yield break; }

            Hanging.Pose(spec, new Vec(spot.x, spot.y + 1.9f, spot.z + 0.125 + spec.D / 2 + Hanging.Gap), new Vec(0, 0, 1), 0, out var pos, out var rot);
            var before = RunaIds();
            string refused = tv.Hold() ? Overlay.PutHung(tv, RundPoint(pos), RundRot(rot), x => true, p) : "it can't be taken";
            yield return Wait(3f);
            var made = RunaIds().Where(i => !before.Contains(i)).ToList();
            var wall = RundLive("hung-tv-wall");
            bool hung = refused == null && made.Count == 1 && wall != null && Overlay.HungCount(wall) == 1;
            Check($"rund hung: {name} of the game's hangs on the wall", hung, refused ?? $"{made.Count} new records");
            if (!hung) yield break;
            string id = made[0];
            yield return ReviewGamesOwnWords(id, spot);
            wall = RundLive("hung-tv-wall");

            bool gone = Overlay.Delete(wall, p, "Wall deleted");
            yield return Wait(3f);
            var record = RunaItem(id);
            Check("rund hung: the wall goes, the game's thing with it", gone && !RunaIds().Contains("hung-tv-wall") && record != null && record.Deleted,
                $"deleted {gone}, {name} marked deleted {record?.Deleted}");
            string first = Overlay.Undo(p);
            yield return Wait(4f);
            Check("rund hung: the first undo brings the wall back", RunaIds().Contains("hung-tv-wall"), first ?? "nothing to undo");
            string second = Overlay.Undo(p);
            yield return Wait(8f);
            record = RunaItem(id);
            var back = ModWorldObjects.All.FirstOrDefault(o => o.IsValid && o.Origin.PrefabId == prefab && Vector3.Distance(o.Origin.Position, home) < 0.05f);
            float off = back == null ? -1f : Vector3.Distance(back.GameObject.transform.position, RundPoint(pos));
            Check($"rund hung: the second undo brings {name} back to the wall", record != null && !record.Deleted && back != null && off < 0.05f,
                $"{second}; {(back == null ? "not there" : $"{off:F3} m from there")}");
        }
    }
}
