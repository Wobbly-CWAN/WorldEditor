// Run D, the walls review's fixes that only the game can show. Each sits in the
// section it belongs to; s:doorsfix and s:hungfix run only these, without the rest of s:doors and s:hung.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static bool RundHandOnWall(ModPlayer p) => BuildMode.SessionOf(p)?.Slots.Hung == true;

        // ---- doors: 6 (a copied doorway keeps its opening) and 7 (a large opening in a narrow doorway) ----

        private IEnumerator ReviewDoorways()
        {
            var p = Player(0);
            var c = RundBare(_field + new Vector3(-8f, 0f, 14f)) + Vector3.up * 0.25f;
            var narrow = RundBare(c + new Vector3(10f, 0f, 0f));
            var records = new StringBuilder();
            RundFloorLine(records, "rv-floor", c);
            RundLine(records, "rv-door", "wall.door", c + new Vector3(0f, 0f, -2f), 0f, 4f, 4f, 0.25f);
            records.Length -= 1;
            records.Append(",\"hole\":[2.5,3]}");
            RundLine(records, "rv-plain", "wall", c + new Vector3(0f, 0f, 2f), 0f, 4f, 4f, 0.25f);
            // Three metres wide, with the opening of the three widest doors: nothing would be left of it.
            RundLine(records, "rv-narrow", "wall.door", narrow, 0f, 3f, 4f, 0.25f);
            records.Length -= 1;
            records.Append(",\"hole\":[3.24,4.08]}");
            var ready = new Outcome();
            yield return RundPlant("rund doors, the review's walls", records, ready);
            if (!ready.Ok) yield break;

            var wall = RundLive("rv-narrow").GameObject.transform;
            int corners = wall.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh == null ? 0 : f.sharedMesh.vertexCount);
            bool Hits(float along) => Physics.RaycastAll(wall.position + wall.rotation * new Vector3(along, 1f, -1f), wall.forward, 2f, ~0,
                QueryTriggerInteraction.Ignore).Any(h => h.collider.transform.IsChildOf(wall));
            Check("rund doors, a 3 m doorway with a 3.24 x 4.08 opening: it has a mesh", corners > 0, $"{corners} corners");
            Check("rund doors, that doorway: solid at its sides, open in the middle", Hits(-1.2f) && Hits(1.2f) && !Hits(0f),
                $"left {Hits(-1.2f)}, right {Hits(1.2f)}, middle {Hits(0f)}");
            var side = wall.position + wall.right * 1.15f + Vector3.up;
            var pointed = ModWorldObjects.At(new Ray(side - wall.forward * 3f, wall.forward), 10f);
            Check("rund doors, that doorway: it can be pointed at", pointed != null && pointed == RundLive("rv-narrow"), Named(pointed));

            var flying = new Outcome();
            yield return RundFly(p, "rund doors, that doorway's window", flying);
            if (!flying.Ok) yield break;
            var open = new Outcome();
            yield return RundChange(p, side, side + wall.forward * 5f, side.y + 12f, "rund doors, the narrow doorway", open);
            Check("rund doors, that doorway: X opens its window", open.Ok, open.Detail);
            yield return Shot("rund-walls-doors-narrow");
            KitProbe.Window(p)?.Close();
            yield return Frames(5);

            // Another one of the doorway with the large opening, into the plain wall's place.
            yield return RundFly(p, "rund doors, the copied doorway", flying);
            if (!flying.Ok) yield break;
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            var door = RundLive("rv-door").GameObject.transform;
            var post = door.position + door.right * 1.62f + Vector3.up;
            yield return RundView(p, post, c, c.y + 14f);
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 10f, "another doorway in the hand");
            yield return Wait(1f);
            var held = BuildMode.HeldBy(p);
            var opening = held == null ? null : Overlay.ShapeHole(held);
            Check("rund doors, another one of the large doorway: it is in the hand with its opening",
                held != null && Overlay.CopyKey(held) == "wall.door" && opening != null && Mathf.Abs(opening[0] - 2.5f) < 0.01f,
                $"held {Named(held)}, {(opening == null ? "no opening" : Numbers(opening))}, '{RundTitle(p)}'");
            if (held == null) yield break;
            var slot = RundMap().For("wall.door").FirstOrDefault(s => s.Taken == "rv-plain");
            Check("rund doors, the copy: the plain wall offers its place", slot != null);
            if (slot == null) yield break;
            var aimed = new Outcome();
            yield return AimAt(p, slot, c, aimed);
            Check("rund doors, the copy: it stands in the wall's place", aimed.Ok, aimed.Detail);
            if (!aimed.Ok) yield break;
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            var record = RunaItem("rv-plain");
            var hole = record?.Hole;
            Check("rund doors, the copy: the wall is a doorway with the large opening", record != null && record.Key == "wall.door"
                && hole != null && Mathf.Abs(hole[0] - 2.5f) < 0.01f && Mathf.Abs(hole[1] - 3f) < 0.01f,
                record == null ? "no record" : $"{record.Key}, {(hole == null ? "no opening" : Numbers(hole))}; '{NotifyText(LocalPc(), "Upper center")}'");
            yield return Shot("rund-walls-doors-copy");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        // ---- walls: 8 (a yard with odd lengths closes at its corner) ----

        private IEnumerator ReviewCorner()
        {
            var p = Player(0);
            var fence = RowPieces().FirstOrDefault(s => s.Role == 'F' && s.W > 6.3 && s.W < 6.5);
            Check("rund walls, the corner: the Build menu has a 6.4 m fence", fence != null);
            if (fence == null) yield break;
            var flying = new Outcome();
            yield return RundFly(p, "rund walls, the corner", flying);
            if (!flying.Ok) yield break;
            // One fence ends at the corner going along x, the other 1.70 m away going along z.
            const float left = 1.7f;
            float half = (float)fence.Pitch / 2f;
            var corner = RundBare(_field + new Vector3(12f, 0f, -30f)) + Vector3.down * 0.05f;
            var records = new StringBuilder();
            PieceLine(records, "walls-corner-a", fence, corner + new Vector3(-half, 0f, 0f));
            PieceLine(records, "walls-corner-b", fence, corner + new Vector3(0f, 0f, left + half), 90f);
            Check("rund walls, the corner: the two fences are written", UseFile(WithRecords(RundBaseText(), records)));
            var got = new Outcome();
            yield return RunaWait(() => RundLive("walls-corner-a") != null && RundLive("walls-corner-b") != null, 30f, "the corner's fences", got);
            if (!got.Ok) { Check("rund walls, the corner: the two fences stand", false); yield break; }
            yield return Wait(1f);
            var middle = corner + new Vector3(0f, 0f, left / 2f);
            var gap = WallSlot("rail", middle);
            Check("rund walls, the corner: a place of 1.70 m closes it", gap != null && Mathf.Abs(gap.Size[0] - left) < 0.05f,
                gap == null ? "no place" : $"{gap.Size[0]:F2} m");
            if (gap == null) yield break;
            var made = new List<string>();
            yield return WallInto(p, "rail", gap, corner + new Vector3(-3f, 0f, 3f), made, "rund walls, the corner's gap");
            if (made.Count > 0)
            {
                var record = RunaItem(made[0]);
                Check("rund walls, the corner: the fence there is 1.70 m long", Mathf.Abs(record.Size[0] - left) < 0.05f, $"{record.Size[0]:F2} m");
            }
            yield return WallView(p, middle + Vector3.up, middle + new Vector3(7f, 8f, -8f));
            yield return Shot("rund-walls-corner");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        // ---- things on walls: 12 ("Only the building" leaves the game's fence its picture) ----

        private IEnumerator ReviewFencePicture()
        {
            var p = Player(0);
            var picture = Pieces.Find("b874051a86483624aa7c8549b632ff8c");   // Story Counter 1
            var old = Pieces.Find("f5dda11dcdc220a4581375163cc7d219");       // Old Plain Wall
            var c = RundBare(_field + new Vector3(14f, 0f, 18f)) + Vector3.up * 0.25f;
            var records = new StringBuilder();
            RundFloorLine(records, "hung-edge-floor", c);
            PieceLine(records, "hung-edge-fence", old, c + new Vector3(0f, 0f, 2f));
            var ready = new Outcome();
            yield return HungPlant("rund hung, a fence on a floor's edge", records, new[] { "hung-edge-floor", "hung-edge-fence" }, ready);
            if (!ready.Ok) yield break;
            int had = _hungUp.Count;
            yield return HangOn(p, picture, "hung-edge-fence", c + new Vector3(0f, 1.9f, 2f + (float)old.D / 2f), Vector3.forward,
                "rund hung, on the fence at the floor's edge");
            if (_hungUp.Count == had) yield break;
            string thing = _hungUp[had].Thing;
            _hungUp.RemoveAt(had);   // it stays behind: the other parts' checks aren't about it
            var floor = RundLive("hung-edge-floor");
            var info = floor == null ? null : Overlay.BuildingOf(floor);
            bool both = info != null && info.Things.Contains("hung-edge-fence") && info.Things.Contains(thing);
            Check("rund hung: the game's fence at the edge and its picture both count as furniture", both, info == null ? "no building"
                : $"fence {(info.Parts.Contains("hung-edge-fence") ? "a part" : info.Things.Contains("hung-edge-fence") ? "furniture" : "not in it")}, "
                + $"picture {(info.Parts.Contains(thing) ? "a part" : info.Things.Contains(thing) ? "furniture" : "not in it")}");
            if (info == null) yield break;
            bool gone = Overlay.DeleteBuilding(info, false, p);
            yield return Wait(3f);
            var ids = RunaIds();
            Check("rund hung: 'Only the building' leaves the fence and the picture on it", gone && !ids.Contains("hung-edge-floor")
                && ids.Contains("hung-edge-fence") && ids.Contains(thing) && RundLive(thing) != null,
                $"deleted {gone}, floor {ids.Contains("hung-edge-floor")}, fence {ids.Contains("hung-edge-fence")}, picture {ids.Contains(thing)}");
            yield return Shot("rund-walls-hung-fence");
        }

        // ---- things on walls: 10 (nothing hangs on a car) ----

        // The car is planted by a record beside a brick wall, the kit is first shown to hold on that wall, and only then
        // aimed at the car. That a car can be put down by hand is a check of its own, after.
        private IEnumerator ReviewNotOnCar()
        {
            var p = Player(0);
            var kit = Pieces.Find("951449c3b12847f4b951869e3c1b9603");     // the First Aid Kit
            var flying = new Outcome();
            yield return RundFly(p, "rund hung, a car", flying);
            if (!flying.Ok) yield break;
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
            var cars = new[] { "Camper Van", "Hatchback" }
                .Select(name => RunaItems().FirstOrDefault(i => i.Kind == 'V' && i.Name.Contains(name) && ModWorldObjects.IsKnown(i.Key)))
                .Where(i => i != null).ToList();
            var spot = RundBare(_field + new Vector3(0f, 0f, 18f));
            var beside = RundBare(spot + new Vector3(8f, 0f, 0f));
            var wall = Pieces.Find(BrickPlain);
            CatalogueItem item = null;
            foreach (var one in cars)
            {
                var records = new StringBuilder();
                records.Append(RunaLine("hung-car", one.Key, one.Name, spot + Vector3.up * 0.6f));
                PieceLine(records, "hung-car-wall", wall, beside);
                _store.Flush();
                bool written = UseFile(WithRecords(RundBaseText(), records));
                var got = new Outcome();
                yield return RunaWait(() => RundLive("hung-car") != null && RundLive("hung-car-wall") != null, 60f, "the car and the wall", got);
                if (written && got.Ok)
                {
                    item = one;
                    break;
                }
                Info($"[rund] hung, a car: no {one.Name} after 60 s ({(RundLive("hung-car-wall") == null ? "nor the wall" : "the wall stands")})");
            }
            Check("rund hung, a car: one stands beside a wall", item != null, $"{cars.Count} to try");
            if (item == null) yield break;
            var car = RundLive("hung-car");
            yield return RuncRested(car, 10f);

            var ready = new Outcome();
            yield return RundHold(p, kit.Key, ready);
            if (!ready.Ok) yield break;
            // The control: without it the check on the car could pass for nothing.
            var face = beside + Vector3.up * 1.9f + Vector3.forward * (float)(wall.D / 2);
            yield return WallView(p, face, face + Vector3.forward * 7f + Vector3.up);
            yield return Wait(1f);
            Check("rund hung, a car: the kit is on the wall beside it", RundHandOnWall(p), $"outline {RundOutline(p)}, '{RundTitle(p)}'");
            yield return Shot("rund-walls-hung-control");

            // A side of the car that the view meets upright, so that only its being a car keeps the thing off.
            bool met = false;
            var seen = new List<string>();
            var box = Box(car.GameObject);
            var turn = car.GameObject.transform;
            foreach (var (way, low) in new[] { turn.right, -turn.right, turn.forward, -turn.forward }.SelectMany(w => new[] { (w, 0f), (w, -0.35f) }))
            {
                var aim = box.center + Vector3.up * low;
                yield return WallView(p, aim, aim + Flat(way) * 7f + Vector3.up * 0.5f);
                var from = CameraAt(p);
                var ray = new Ray(from, (aim - from).normalized);
                if (!ModWorldObjects.Surface(ray, Aim.Reach, out _, out var normal))
                {
                    seen.Add("nothing");
                    continue;
                }
                var on = ModWorldObjects.At(ray, Aim.Reach);
                seen.Add($"{Named(on)} ({(on == null ? "-" : Overlay.IdFor(on) ?? "-")}), {normal.y:F2} up");
                met = on != null && Overlay.IdFor(on) == "hung-car" && Mathf.Abs(normal.y) <= (float)Hanging.MostTilt;
                if (met) break;
            }
            Check("rund hung, a car: the view meets an upright side of it", met, string.Join("; ", seen.ToArray()));
            if (met)
            {
                yield return Wait(1f);
                Check("rund hung, a car: the kit isn't put on it", BuildMode.HeldBy(p) != null && !RundHandOnWall(p) && RundOutline(p) != "red",
                    $"on a wall {RundHandOnWall(p)}, outline {RundOutline(p)}, '{RundTitle(p)}'");
                yield return Shot("rund-walls-hung-car");
                var before = RunaIds();
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(2f);
                var added = RunaIds().Where(i => !before.Contains(i)).ToList();
                var hung = RunaIds().Select(RundLive).Where(o => o != null && Overlay.HungCount(o) > 0).ToList();
                Check("rund hung, a car: put down it is a loose thing, hanging on nothing", added.Count == 1 && hung.Count == 0,
                    $"{added.Count} new records; {hung.Count} with something on them; '{NotifyText(LocalPc(), "Upper center")}'");
            }
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.7f);

            yield return ReviewCarByHand(p, item);
        }

        private IEnumerator ReviewCarByHand(ModPlayer p, CatalogueItem item)
        {
            var spot = RundBare(_field + new Vector3(-12f, 0f, 18f));
            yield return RunaPick(p, item);
            yield return WallView(p, spot, spot + new Vector3(0f, 8f, -10f));
            string outline = RundOutline(p), title = RundTitle(p), said = "";
            var before = RunaIds();
            var cars = new HashSet<ModWorldObject>(ModWorldObjects.All.Where(o => o.IsValid && o.IsSpawned && o.IsVehicle));
            float far = Vector3.Distance(CameraAt(p), spot);
            Info($"[rund] hung, a car by hand: outline {outline}, '{title}', {before.Count} records, the camera {far:F1} m from the aim");
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            for (float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 3f;)
            {
                if (said.Length == 0) said = NotifyText(LocalPc(), "Upper center") ?? "";
                yield return null;
            }
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            var record = added.Count == 1 ? RunaItem(added[0]) : null;
            string where = string.Join(", ", ModWorldObjects.All.Where(o => o.IsValid && o.IsSpawned && o.IsVehicle && !cars.Contains(o))
                .Select(o => $"{Named(o)} at {o.GameObject.transform.position:F1}").ToArray());
            Check($"rund hung, a car by hand: a {item.Name} is put down within 3 m of the aim",
                record != null && Flat2(RundPoint(record.Pos), spot) < 3f,
                $"{added.Count} new records; text '{said}', outline {outline}, camera {far:F1} m; new vehicles: {(where.Length == 0 ? "none" : where)}; aim {spot:F1}");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }

        // ---- things on walls: 11 (the words about a house with one of the game's own TVs, and a door over it) ----

        // wall has the game's thing on it (record id) and stands at the edge of the floor "hung-tv-floor".
        private IEnumerator ReviewGamesOwnWords(string id, Vector3 spot)
        {
            var p = Player(0);
            var flying = new Outcome();
            yield return RundFly(p, "rund hung, the words", flying);
            if (!flying.Ok) yield break;

            var floor = RundLive("hung-tv-floor");
            var info = floor == null ? null : Overlay.BuildingOf(floor);
            bool inIt = info != null && (info.Parts.Contains(id) || info.Things.Contains(id));
            Check("rund hung: the house under that wall has the game's thing in it", inIt, info == null ? "no building" : $"{info.Count} in it");
            if (inIt)
            {
                Check("rund hung: such a house is not said to be gone for good", Overlay.UndoBringsBack(info, true),
                    $"mission place {!Overlay.UndoBringsBack(floor)}");
                var open = new Outcome();
                var aim = spot + new Vector3(0f, 0f, -3f);
                yield return RundChange(p, aim, spot + new Vector3(0f, 0f, 2f), spot.y + 14f, "rund hung, the house with it", open);
                if (open.Ok && RundPressRow(p, BuildingRules.DeleteLabel, "rund hung, the house with it"))
                {
                    var kept = new Outcome();
                    yield return RundAnswerPrompt(BuildingRules.DeleteChoices(info.Things.Count), 0, kept, null, "can't be put back");
                    Check("rund hung: the question doesn't say it can't be put back", kept.Ok, kept.Detail);
                }
                KitProbe.Window(p)?.Close();
                yield return Frames(5);
            }

            // A door through the middle of that wall would cut the thing off it.
            var door = Pieces.Find("3882e005b118e6347a123ef5c487575a");   // the House Front Door
            var ready = new Outcome();
            yield return RundHold(p, door.Key, ready);
            if (!ready.Ok) yield break;
            var slot = RundMap().For(door.Key).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == "hung-tv-wall");
            Check("rund hung, a door over the game's thing: the wall offers a place", slot != null);
            if (slot != null)
            {
                var at = new Vector3((float)slot.Aims[0][0], (float)slot.Aims[0][1], (float)slot.Aims[0][2]);
                // From behind the wall, where the thing isn't in the way of the view.
                yield return WallView(p, at, at + new Vector3(0f, 5f, -7f));
                var before = RunaIds();
                yield return PressHold(p, ModFlyButton.Use, 0.1f);
                yield return Wait(1f);
                string banner = NotifyText(LocalPc(), "Upper center") ?? "", line = RundTitle(p);
                yield return Shot("rund-walls-hung-door");
                yield return Wait(1f);
                var record = RunaItem(id);
                Check($"rund hung, a door over the game's thing: it says '{Hanging.TakeOff}'", banner == Hanging.TakeOff || line == Hanging.TakeOff,
                    $"banner '{banner}', line '{line}'");
                Check("rund hung, a door over the game's thing: nothing is put down or taken off", RunaIds().SetEquals(before)
                    && record != null && !record.Deleted, $"{before.Count} records before, {RunaIds().Count} after");
            }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(0.5f);
        }
    }
}
