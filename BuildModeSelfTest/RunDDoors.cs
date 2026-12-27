// Run D, the game's doors in walls, s:doors: every door put by hand into a wall
// of its own, forty in a line-up. What a number can say is checked here (the wall became a doorway with the door's
// opening, a ray goes through it and not through the wall beside it); pictures rund-walls-doors-* are judged by eye. Then the
// character walks into every door that isn't looks only: the leaf gives way, it gets through, the door swings shut and the
// wall beside it stops it; the same after a save and load, and for a house with a door once it has been moved. The force
// field has no leaf: its lock switches it, and that is what's checked. A guest is tried by hand. s:doorsfix does all of it
// with six doors.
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
        private const int DoorsInARow = 8;
        private const float DoorsApart = 6f, DoorRowsApart = 9f;

        // A door lower than the character can't say anything by being walked into.
        private const double DoorWalkable = 2.2;

        // The loose ones, hung on the world by a hinge: Door, Door 2, Door 3.
        private static readonly string[] HingeDoors =
            { "38779c9653e8f684cab84123989672e1", "a32e9995f50889947b8e7a3d65fd3560", "c372973e7146c9e4ca981fabfc43c741" };
        // And the Red Gravity Door, the Force Field Door and the House Front Door.
        private static readonly string[] FewDoors = HingeDoors.Concat(new[]
            { "b8db0da9f50c42b419bdf9cfcf403ccc", "0b7731a3b516e9340b1b93e46c9c753e", "3882e005b118e6347a123ef5c487575a" }).ToArray();

        private readonly List<(string Door, string Wall, PieceSpec Piece)> _doorsIn = new List<(string, string, PieceSpec)>();

        private IEnumerator RundDoorsSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund doors", at);
            if (!at.Ok) yield break;
            _doorsIn.Clear();
            if (RunDWords.OnlyStreamed(Words) || RunDWords.OnlyBeside(Words))
            {
                if (RunDWords.OnlyStreamed(Words)) yield return Guard("rund doors: a door streamed out open", DoorStreamed(), 300f);
                if (RunDWords.OnlyBeside(Words)) yield return Guard("rund doors: beside a swinging door", BesideDoor(), 420f);
                yield return EndCamera();
                _rundDone = true;
                yield break;
            }
            yield return Guard("rund doors: every door into a wall", DoorLine(), 840f);
            yield return Guard("rund doors: walked through", DoorWalks("new"), 720f);
            var again = new Outcome();
            yield return RundWorldAgain(again);
            Check("rund doors: the world loads again", again.Ok, again.Detail);
            if (again.Ok)
            {
                var back = new Outcome();
                yield return RunaField(back);
                if (back.Ok) yield return Guard("rund doors: walked through after a load", DoorWalks("after a load"), 720f);
                if (back.Ok) yield return Guard("rund doors: a house with a door, moved", DoorHouse(), 300f);
                if (back.Ok) yield return Guard("rund doors: a door streamed out open", DoorStreamed(), 300f);
                if (back.Ok) yield return Guard("rund doors: beside a swinging door", BesideDoor(), 420f);
            }
            // Last: it takes the line-up away.
            yield return Guard("rund doors: the review's doorways", ReviewDoorways(), 300f);
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator DoorLine()
        {
            var p = Player(0);
            var doors = Pieces.All.Where(s => s.Role == 'D' && Catalogue.Offered(s.Key) && ModWorldObjects.IsKnown(s.Key))
                .OrderBy(s => s.Key, System.StringComparer.Ordinal).ToList();
            if (RunDWords.OnlyDoorsFix(Words)) doors = doors.Where(s => FewDoors.Contains(s.Key)).ToList();
            Info($"[rund] doors: {doors.Count}: {string.Join(", ", doors.Select(s => Catalogue.Find(s.Key).Name))}");
            var start = OnGround(_field + new Vector3(-DoorsApart * (DoorsInARow - 1) / 2f, 0f, -10f));
            var spots = new List<Vector3>();
            var records = new StringBuilder();
            for (int i = 0; i < doors.Count; i++)
            {
                var spot = OnGround(start + new Vector3(i % DoorsInARow * DoorsApart, 0f, -(i / DoorsInARow) * DoorRowsApart));
                spots.Add(spot);
                RundLine(records, "doors-wall-" + i, "wall", spot, 0f, 4f, 4f, 0.25f);
            }
            var ready = new Outcome();
            yield return RundPlant("rund doors, the walls", records, ready);
            if (!ready.Ok) yield break;
            int done = 0;
            for (int i = 0; i < doors.Count; i++)
            {
                var piece = doors[i];
                string name = Catalogue.Find(piece.Key).Name, wall = "doors-wall-" + i;
                var slot = RundMap().For(piece.Key).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == wall);
                Check($"rund doors, {name}: the wall offers a place", slot != null);
                if (slot == null) continue;
                var made = new List<string>();
                yield return PieceInto(p, piece.Key, slot, made, $"rund doors, {name}");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
                if (made.Count > 0)
                {
                    done++;
                    DoorOpening(name, wall, piece);
                    _doorsIn.Add((made[0], wall, piece));
                }
                if (i % DoorsInARow == DoorsInARow - 1 || i == doors.Count - 1)
                {
                    int row = i / DoorsInARow;
                    var middle = start + new Vector3(DoorsApart * (DoorsInARow - 1) / 2f, 2f, -row * DoorRowsApart);
                    yield return WallView(p, middle, middle + new Vector3(0f, 4f, -7f));
                    yield return Shot("rund-walls-doors-" + (row + 1));
                }
            }
            Info($"[rund] doors: {done} of {doors.Count} went into a wall");
        }

        private void DoorOpening(string name, string id, PieceSpec piece)
        {
            var record = RunaItem(id);
            var hole = record.Hole;
            Check($"rund doors, {name}: the wall is a doorway with its opening", record.Key == "wall.door" && hole != null
                && Mathf.Abs(hole[0] - (float)piece.W) < 0.05f, $"{record.Key}, {(hole == null ? "no opening" : Numbers(hole))}");
            var built = RunaBuilt().Get(id);
            if (hole == null || built == null || !built.IsValid) return;
            var wall = built.GameObject.transform;
            float high = Mathf.Min(1f, hole[1] / 2f);
            bool Hits(float along) => Physics.RaycastAll(wall.position + wall.rotation * new Vector3(along, high, -1f), wall.forward, 2f, ~0,
                QueryTriggerInteraction.Ignore).Any(h => h.collider.transform.IsChildOf(wall));
            // Beside the opening, where the wall has something beside it.
            float beside = hole[0] / 2f + 0.05f;
            Check($"rund doors, {name}: open in the middle, solid beside", !Hits(0f) && (beside > 1.99f || Hits(beside)),
                $"middle {Hits(0f)}, at {beside:F2} m {Hits(beside)}");
        }

        private sealed class DoorTry
        {
            internal bool Through;
            internal float Degrees, Metres;
        }

        // Out of Build Mode, so the game's own input moves the character.
        private IEnumerator DoorOnFoot()
        {
            var p = Player(0);
            KitProbe.Window(p)?.Close();
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
        }

        private IEnumerator DoorWalks(string when)
        {
            yield return DoorOnFoot();
            int walked = 0;
            foreach (var (door, wall, piece) in _doorsIn)
            {
                var item = Catalogue.Find(piece.Key);
                if (item.Looks) continue;
                string what = $"rund doors, {item.Name}, {when}";
                var got = new Outcome();
                yield return RunaWait(() => RundLive(door) != null && RundLive(wall) != null, 30f, "the door and its wall", got);
                Check($"{what}: the door and its wall stand", got.Ok);
                if (!got.Ok) continue;
                walked++;
                yield return DoorWalked(door, wall, piece, what, 1f);
            }
            Info($"[rund] doors, {when}: {walked} walked into");
        }

        // From the side way says first, then from the other: not every door swings both ways.
        private IEnumerator DoorWalked(string door, string wall, PieceSpec piece, string what, float way)
        {
            var at = RundThing(wall)?.transform;
            var leaves = RundThing(door);
            if (at == null || leaves == null)
            {
                Check($"{what}: the door and its wall stand to be walked into", false, $"door {leaves != null}, wall {at != null}");
                yield break;
            }
            var field = PoseScript<DoorForceField>(RundLive(door));
            var seen = new DoorTry();
            if (field != null) yield return DoorField(door, field, at, what, way);
            else
            {
                var shut = leaves.GetComponentsInChildren<Transform>().Select(t => (T: t, t.localPosition, t.rotation)).ToList();
                void Look()
                {
                    foreach (var (t, pos, rot) in shut)
                    {
                        if (t == null) continue;
                        seen.Degrees = Mathf.Max(seen.Degrees, Quaternion.Angle(t.rotation, rot));
                        seen.Metres = Mathf.Max(seen.Metres, Vector3.Distance(t.localPosition, pos));
                    }
                }
                yield return DoorPass(at, 0f, way, seen, Look);
                if (!seen.Through)
                {
                    way = -way;
                    yield return DoorPass(at, 0f, way, seen, Look);
                }
                bool low = piece.H < DoorWalkable;
                string said = $"the leaf swung {seen.Degrees:F0} degrees, slid {seen.Metres:F2} m, {(seen.Through ? "got through" : "stopped")}";
                bool opened = seen.Through && (seen.Degrees > 15f || seen.Metres > 0.2f);
                if (low) Info($"[rund] {what}: {piece.H:F2} m high, lower than the character; {said}");
                else
                {
                    Check($"{what}: it opens and the character walks through", opened, said);
                    if (!opened) DoorState(door, what + ", didn't open");
                }
                float Degrees() => shut.Max(x => x.T == null ? 0f : Quaternion.Angle(x.T.rotation, x.rotation));
                float Metres() => shut.Max(x => x.T == null ? 0f : Vector3.Distance(x.T.localPosition, x.localPosition));
                bool Shut() => Degrees() < 10f && Metres() < 0.15f;
                var closed = new Outcome();
                yield return Until(Shut, 3f, closed);
                bool left = !closed.Ok;
                if (left)
                {
                    // A door with a sensor stays open for as long as the character is near: from well outside it.
                    yield return StandUp(LocalPc(), OnGround(_field), at.position);
                    yield return Until(Shut, 10f, closed);
                }
                // Under 10 degrees once is a leaf in passing: judged again after it has had time to rest.
                if (closed.Ok) yield return Wait(2f);
                // A door taken away has no leaf to measure, which would read as shut.
                bool there = RundThing(door) != null;
                bool rests = there && closed.Ok && Shut();
                Check($"{what}: it closes again", rests, there
                    ? $"{Degrees():F1} degrees and {Metres():F2} m from shut 2 s later{(left ? ", after the character left" : "")}"
                    : "the door isn't there");
                if (!rests) DoorState(door, what + ", didn't shut");
                if (HingeDoors.Contains(piece.Key))
                {
                    var record = RunaItem(door);
                    var stands = RundThing(door);
                    float off = record?.Pos == null || stands == null ? float.MaxValue : Vector3.Distance(stands.transform.position, RundPoint(record.Pos));
                    Check($"{what}: shut again it is at most 0.1 m from its record's place", off <= 0.1f, $"{off:F2} m");
                    if (off > 0.1f) DoorState(door, what + ", off its place");
                }
            }
            // Where the wall has room for the character beside the opening.
            var hole = RunaItem(wall)?.Hole;
            if (hole == null || hole[0] > 2.4f) yield break;
            if (at == null) { Check($"{what}: its wall is still there to be walked into", false); yield break; }
            var beside = new DoorTry();
            yield return DoorPass(at, (hole[0] / 2f + 2f) / 2f, way, beside, () => { });
            Check($"{what}: the wall beside it stops the character", !beside.Through);
        }

        // The Force Field Door has no leaf: an open passage until its lock locks, then a field stands in it.
        private IEnumerator DoorField(string door, DoorForceField field, Transform at, string what, float way)
        {
            var theLock = PoseScript<BuyableHouseLock>(RundLive(door));
            var sheet = PoseMember(field, "forceFieldInstance") as GameObject;
            Check($"{what}: it has its lock and its field", theLock != null && sheet != null, $"lock {theLock != null}, field {sheet != null}");
            if (theLock == null || sheet == null) yield break;
            var open = new DoorTry();
            yield return DoorPass(at, 0f, way, open, () => { });
            Check($"{what}: with its field off the character walks through", open.Through && !sheet.activeInHierarchy,
                $"field {sheet.activeInHierarchy}, {(open.Through ? "got through" : "stopped")}");
            try
            {
                theLock.Lock();
                yield return Wait(0.5f);
                var locked = new DoorTry();
                yield return DoorPass(at, 0f, way, locked, () => { });
                Check($"{what}: locked, its field stops the character", !locked.Through && sheet.activeInHierarchy,
                    $"field {sheet.activeInHierarchy}, {(locked.Through ? "got through" : "stopped")}");
            }
            finally { theLock.Unlock(); }
            yield return Wait(0.5f);
            var again = new DoorTry();
            yield return DoorPass(at, 0f, way, again, () => { });
            Check($"{what}: unlocked, the character walks through again", again.Through && !sheet.activeInHierarchy,
                $"field {sheet.activeInHierarchy}, {(again.Through ? "got through" : "stopped")}");
        }

        // What tells a frozen leaf (kinematic) from a hinge with the wrong zero (an angle at rest) from a jammed one (an
        // overlap): one line in the log.
        private void DoorState(string door, string what)
        {
            var o = RundLive(door);
            if (o == null || !o.IsValid) { Info($"[rund] {what}: the door isn't there"); return; }
            var t = o.GameObject.transform;
            var body = o.GameObject.GetComponent<Rigidbody>();
            var hinge = o.GameObject.GetComponent<HingeJoint>();
            var record = RunaItem(door);
            string place = record?.Pos == null || record.Rot == null ? "no record"
                : $"{Vector3.Distance(t.position, RundPoint(record.Pos)):F2} m and {Quaternion.Angle(t.rotation, DoorTurned(record.Rot)):F0} degrees from its record";
            var overlaps = new SortedSet<string>();
            foreach (var c in o.GameObject.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                foreach (var other in Physics.OverlapBox(c.bounds.center, c.bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (!other.transform.IsChildOf(t) && Physics.ComputePenetration(c, c.transform.position, c.transform.rotation,
                            other, other.transform.position, other.transform.rotation, out _, out float deep) && deep > 0.005f)
                        overlaps.Add($"{other.transform.root.name}/{other.name} {deep:F2} m");
            }
            string swing = hinge == null ? "no hinge"
                : $"hinge angle {hinge.angle:F1}, anchor {hinge.connectedAnchor.ToString("F2")}, spring to {hinge.spring.targetPosition:F0}";
            Info($"[rund] {what}: IsFixed {o.IsFixed}, isKinematic {(body == null ? "no body" : body.isKinematic.ToString())}, {swing}, "
                + $"root at {t.position.ToString("F2")}, {place}, overlaps [{string.Join("; ", overlaps)}]");
        }

        private static Quaternion DoorTurned(float[] q) => new Quaternion(q[0], q[1], q[2], q[3]);

        // Null when the thing isn't there: streaming can take it away between two steps.
        private static GameObject RundThing(string id) => RundLive(id)?.GameObject;

        // Stands 2 m on one side of the wall and walks to 2.5 m on the other, along metres from the wall's middle.
        private IEnumerator DoorPass(Transform wall, float along, float way, DoorTry seen, System.Action look)
        {
            var normal = wall.forward * way;
            var middle = wall.position + wall.right * along;
            var from = middle - normal * 2f;
            var to = middle + normal * 2.5f;
            yield return StandUp(LocalPc(), from, to);
            // Whatever the game offers to the key beside it (a door with a button of its own).
            yield return WalkTowards(middle - normal * 0.8f, 3f, () => { look(); return false; }, 0f);
            LampPress();
            yield return WalkTowards(to, 4f, () => { look(); return false; }, 0f);
            seen.Through = Vector3.Dot(Hips() - wall.position, normal) > 0.5f;
        }

        // One of the game's gates that turns as a whole and isn't a door to us: 3.93 m wide, so it fills a floor's edge.
        private const string HouseGate = "6504b4d1921f4b946860cd513834be65";

        // A floor with three walls, a door put into one by hand and a gate on the bare edge: the door walked through, then
        // the house moved and turned with the gate standing open.
        private IEnumerator DoorHouse()
        {
            var p = Player(0);
            var piece = Pieces.All.First(s => s.Key == "3882e005b118e6347a123ef5c487575a");   // the House Front Door
            var on = new Outcome();
            yield return Begin(p, on);
            if (!on.Ok) yield break;
            var c = OnGround(_field + new Vector3(-8f, 0f, 14f)) + Vector3.up * 0.25f;
            var records = new StringBuilder();
            RundFloorLine(records, "doors-house-floor", c);
            RundLine(records, "doors-house-s", "wall", c + new Vector3(0f, 0f, -2f), 0f, 4f, 4f, 0.25f);
            RundLine(records, "doors-house-w", "wall", c + new Vector3(-2f, 0f, 0f), 90f, 4f, 4f, 0.25f);
            RundLine(records, "doors-house-e", "wall", c + new Vector3(2f, 0f, 0f), 90f, 4f, 4f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant("rund doors, the house", records, ready);
            if (!ready.Ok) yield break;
            var slot = RundMap().For(piece.Key).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == "doors-house-s");
            Check("rund doors, the house: its wall offers a place", slot != null);
            if (slot == null) yield break;
            var made = new List<string>();
            yield return PieceInto(p, piece.Key, slot, made, "rund doors, the house's door");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            if (made.Count == 0) yield break;
            var north = c + new Vector3(0f, 0f, 2f);
            var edge = RundMap().For(HouseGate).FirstOrDefault(s => s.Kind == SlotKind.Edge
                && Vector2.Distance(new Vector2(s.Pos[0], s.Pos[2]), new Vector2(north.x, north.z)) < 0.1f);
            Check("rund doors, the house: its bare edge offers the gate a place", edge != null);
            var gates = new List<string>();
            if (edge != null)
            {
                yield return Begin(p, on);
                if (on.Ok) yield return PieceInto(p, HouseGate, edge, gates, "rund doors, the house's gate");
                yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }
            yield return DoorOnFoot();
            // From inside first, so there's no step up onto the floor.
            yield return DoorWalked(made[0], "doors-house-s", piece, "rund doors, the house's door", -1f);

            // The last pass started indoors and the wall stopped it: a house isn't taken with someone in it.
            var south = RundLive("doors-house-s");
            if (south != null) yield return StandUp(LocalPc(), OnGround(_field), south.GameObject.transform.position);
            // The gate as it stands when pushed open. Turned here and picked up in the same frame, so it hasn't swung back.
            var gate = gates.Count > 0 ? RundLive(gates[0]) : null;
            Check("rund doors, the house: the gate stands", gate != null);
            Quaternion InFloor() => Quaternion.Inverse(DoorTurned(RunaItem("doors-house-floor").Rot)) * DoorTurned(RunaItem(gates[0]).Rot);
            Vector3 OnFloor() => Quaternion.Inverse(DoorTurned(RunaItem("doors-house-floor").Rot))
                * (RundPoint(RunaItem(gates[0]).Pos) - RundPoint(RunaItem("doors-house-floor").Pos));
            var gateTurned = Quaternion.identity;
            var gateAt = Vector3.zero;
            if (gate != null)
            {
                gateTurned = InFloor();
                gateAt = OnFloor();
                var leaf = gate.GameObject.transform;
                leaf.rotation = DoorTurned(RunaItem(gates[0]).Rot) * Quaternion.Euler(0f, 40f, 0f);
                Info($"[rund] the house's gate: picked up {Quaternion.Angle(leaf.rotation, DoorTurned(RunaItem(gates[0]).Rot)):F1} degrees open");
            }
            var anchor = RundLive("doors-house-s");
            var info = anchor == null ? null : Overlay.BuildingOf(anchor);
            string why = "no building";
            var move = info == null ? null : BuildingMove.Begin(info, p, out why);
            Check("rund doors, the house: it is taken whole, the door with it", move != null && info.Parts.Contains(made[0]), why ?? "");
            if (gate != null) Check("rund doors, the house: the open gate is one of its things",
                move != null && (info.Parts.Contains(gates[0]) || info.Things.Contains(gates[0])), why ?? "");
            if (move == null) yield break;
            var was = RundPoint(RunaItem(made[0]).Pos);
            // How the door is turned against its wall, by the records.
            Quaternion InWall() => Quaternion.Inverse(DoorTurned(RunaItem("doors-house-s").Rot)) * DoorTurned(RunaItem(made[0]).Rot);
            var turnedBefore = InWall();
            move.MoveTo(move.From + new Vector3(-9f, 0f, 3f), 90f);
            yield return Wait(1f);
            string refused = move.PutDown(x => true);
            Check("rund doors, the house: it is put down 9 m away, turned", refused == null, refused ?? "");
            if (refused != null) yield break;
            yield return Wait(3f);
            float moved = Vector3.Distance(was, RundPoint(RunaItem(made[0]).Pos));
            Check("rund doors, the house: the door came along", moved > 3f, $"{moved:F2} m");
            float askew = Quaternion.Angle(turnedBefore, InWall());
            Check("rund doors, the house: the door is recorded turned as its wall is", askew < 1f || askew > 179f, $"{askew:F1} degrees off");
            if (gate != null)
            {
                float off = Quaternion.Angle(gateTurned, InFloor()), strayed = Vector3.Distance(gateAt, OnFloor());
                Check("rund doors, the house: the gate came along, recorded shut and in its place", off < 1f && strayed < 0.05f,
                    $"{off:F1} degrees and {strayed:F2} m off against the floor");
                var there = RundLive(gates[0]);
                float rest = there == null ? float.MaxValue
                    : Quaternion.Angle(there.GameObject.transform.rotation, DoorTurned(RunaItem(gates[0]).Rot));
                Check("rund doors, the house: the moved gate rests shut", rest < 5f, $"{rest:F1} degrees from its record, 3 s after");
            }
            yield return DoorWalked(made[0], "doors-house-s", piece, "rund doors, the moved house's door", -1f);
        }

        // s:doorpick: the three doors on a hinge on free ground, each pushed open, picked up and put down elsewhere. It must go
        // down as it stood shut. A door that wasn't open at the press says nothing: a FAIL, "not tried".
        private IEnumerator RundDoorPickSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund doorpick", at);
            if (!at.Ok) yield break;
            var records = new StringBuilder();
            var spots = new List<Vector3>();
            for (int i = 0; i < HingeDoors.Length; i++)
            {
                spots.Add(OnGround(_field + new Vector3(6f * (i - 1), 0f, 10f)));
                if (records.Length > 0) records.Append(',');
                records.Append(RunaLine("doorpick-" + i, HingeDoors[i], Catalogue.Find(HingeDoors[i]).Name, spots[i]));
            }
            var ready = new Outcome();
            yield return RundPlant("rund doorpick", records, ready);
            if (!ready.Ok) yield break;
            yield return Wait(2f);
            for (int i = 0; i < HingeDoors.Length; i++)
                yield return Guard($"rund doorpick {i}", DoorPickedUp("doorpick-" + i, OnGround(spots[i] + new Vector3(0f, 0f, 5f))), 90f);
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator DoorPickedUp(string id, Vector3 to)
        {
            var p = Player(0);
            var o = RundLive(id);
            var record = RunaItem(id);
            string what = $"rund doorpick, {record?.Name ?? id}";
            Check($"{what}: it stands", o != null && record != null);
            if (o == null || record == null) yield break;
            var shut = DoorTurned(record.Rot);
            var flying = new Outcome();
            yield return RundFly(p, what, flying);
            if (!flying.Ok) yield break;
            // Pushed open and held there, as somebody leaning on it would, until it's in the hand.
            float open = 0f;
            IEnumerator Push()
            {
                while (o.IsValid && !o.IsHeld)
                {
                    var t = o.GameObject.transform;
                    var body = o.GameObject.GetComponent<Rigidbody>();
                    t.rotation = shut * Quaternion.Euler(0f, 50f, 0f);
                    if (body != null)
                    {
                        body.rotation = t.rotation;
                        if (!body.isKinematic) body.angularVelocity = Vector3.zero;
                    }
                    open = Quaternion.Angle(t.rotation, shut);
                    yield return null;
                }
            }
            var push = StartCoroutine(Push());
            var up = new Outcome();
            yield return PickUp(LocalPc(), p, o, up);
            StopCoroutine(push);
            Check($"{what}: it is picked up", up.Ok, $"'{RundTitle(p)}'");
            if (!up.Ok) yield break;
            if (open <= 30f) Check($"{what}: not tried, it wasn't open when picked up", false, $"{open:F1} degrees");
            else Info($"[rund] {what}: {open:F1} degrees open when picked up");
            yield return LookAt(p, to);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(3f);
            Check($"{what}: it is put down", BuildMode.HeldBy(p) == null, $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
            if (BuildMode.HeldBy(p) != null)
            {
                yield return Tap(p, ModFlyButton.Back);
                yield break;
            }
            _store.Flush();
            var now = RunaItem(id);
            var there = RundLive(id);
            if (now?.Rot == null || there == null) { Check($"{what}: its record and the door are there", false, $"record {now != null}, door {there != null}"); yield break; }
            var put = RundPoint(now.Pos);
            float turned = Quaternion.Angle(DoorTurned(now.Rot), shut), high = put.y - OnGround(put).y;
            Check($"{what}: its record is turned as it stood shut, on the ground", turned < 1f && Mathf.Abs(put.y - to.y) < 0.3f,
                $"{turned:F1} degrees off, {put.y - to.y:F2} m over the ground aimed at ({high:F2} m over what is under it now)");
            float looks = Quaternion.Angle(there.GameObject.transform.rotation, shut);
            Check($"{what}: the door stands shut as recorded", looks < 5f, $"{looks:F1} degrees from shut 3 s later");
            yield return Shot("rund-doorpick-" + id.Substring(id.Length - 1));
        }

        // A wall of its own with a hinged door (the house's records have replaced the line-up's), held open while the player
        // goes far enough for it to be taken away.
        private IEnumerator DoorStreamed()
        {
            var p = Player(0);
            var piece = Pieces.All.First(s => s.Key == HingeDoors[0]);
            var on = new Outcome();
            yield return Begin(p, on);
            if (!on.Ok) yield break;
            const string wallId = "doors-streamed-wall";
            var records = new StringBuilder();
            RundLine(records, wallId, "wall", OnGround(_field + new Vector3(8f, 0f, 14f)), 0f, 4f, 4f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant("rund doors, streamed", records, ready);
            if (!ready.Ok) yield break;
            var slot = RundMap().For(piece.Key).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == wallId);
            Check("rund doors, streamed: its wall offers a place", slot != null);
            if (slot == null) yield break;
            var made = new List<string>();
            yield return PieceInto(p, piece.Key, slot, made, "rund doors, the streamed door");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(2f);
            Check("rund doors, streamed: a hinged door is in the wall", made.Count > 0);
            if (made.Count == 0) yield break;
            var one = (Door: made[0], Wall: wallId, Piece: piece);
            var door = RundLive(one.Door);
            var body = door == null ? null : door.GameObject.GetComponent<Rigidbody>();
            Check("rund doors, streamed: it stands, with its body", body != null);
            if (body == null) yield break;
            _store.Flush();
            var record = RunaItem(one.Door);
            var at = RundPoint(record.Pos);
            var shut = DoorTurned(record.Rot);
            // Pushed open every frame until it's gone. Not frozen: the toolkit hangs a frozen door shut again within a second.
            float open = 0f;
            IEnumerator HoldOpen()
            {
                for (var go = RundThing(one.Door); go != null; go = RundThing(one.Door))
                {
                    go.transform.rotation = shut * Quaternion.Euler(0f, 50f, 0f);
                    var b = go.GetComponent<Rigidbody>();
                    if (b != null)
                    {
                        b.rotation = go.transform.rotation;
                        if (!b.isKinematic) b.angularVelocity = Vector3.zero;
                    }
                    open = Quaternion.Angle(go.transform.rotation, shut);
                    yield return null;
                }
            }
            var watch = StartCoroutine(HoldOpen());
            yield return Wait(2f);   // over the toolkit's look, once a second
            var held = RundLive(one.Door);
            var heldBody = held == null ? null : held.GameObject.GetComponent<Rigidbody>();
            Check("rund doors, streamed: it is held open, not frozen", open > 30f && heldBody != null && !heldBody.isKinematic, $"{open:F1} degrees");
            yield return DoorOnFoot();
            var away = new Outcome();
            yield return Travel(CouchAt.x, CouchAt.z, () => Ground(CouchAt.x, CouchAt.z), away);
            var gone = new Outcome();
            if (away.Ok) yield return Until(() => RundLive(one.Door) == null, 40f, gone);
            StopCoroutine(watch);
            Check("rund doors, streamed: far away, the door is taken away", gone.Ok, away.Ok ? "still there after 40 s" : away.Detail);
            Check("rund doors, streamed: it was open when last seen", open > 30f, $"{open:F1} degrees");
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) yield break;
            var got = new Outcome();
            yield return RunaWait(() => RundLive(one.Door) != null && RundLive(one.Wall) != null, 45f, "the streamed door", got);
            Check("rund doors, streamed: it is there again", got.Ok);
            if (!got.Ok) yield break;
            yield return Wait(3f);
            var again = RundLive(one.Door);
            if (again == null) { Check("rund doors, streamed: it stays there", false, "gone again 3 s after it came back"); yield break; }
            var t = again.GameObject.transform;
            float metres = Vector3.Distance(t.position, at), degrees = Quaternion.Angle(t.rotation, shut);
            Check("rund doors, streamed: it is back shut, fixed and in its place", again.IsFixed && metres <= 0.1f && degrees < 5f,
                $"fixed {again.IsFixed}, {metres:F2} m and {degrees:F1} degrees from its record");
            _store.Flush();
            var now = RunaItem(one.Door);
            float changed = Quaternion.Angle(DoorTurned(now.Rot), shut);
            Check("rund doors, streamed: its record is as it was", changed < 0.5f && Vector3.Distance(RundPoint(now.Pos), at) < 0.01f,
                $"{changed:F1} degrees, {Vector3.Distance(RundPoint(now.Pos), at):F2} m");
            yield return DoorOnFoot();
            yield return DoorWalked(one.Door, one.Wall, one.Piece, "rund doors, the streamed door", 1f);
        }

        private const string BackDoorKey = "1381f6bcf75de164094ca01672a34487", GongKey = "3c7ce4fa63b32db4c971c4fb4a7a7cd3";

        // The door's leaf swings on a body of its own, which the toolkit counts as in the way: a window over its doorway, and
        // two gongs that stand in the leaf, one on either side, so that one comes after the door whichever way they stream in.
        private IEnumerator BesideDoor()
        {
            const string what = "rund doors, beside", wallId = "doors-beside-wall", floorId = "doors-beside-floor";
            var p = Player(0);
            var piece = Pieces.All.First(s => s.Key == BackDoorKey);
            var on = new Outcome();
            yield return Begin(p, on);
            if (!on.Ok) yield break;
            var records = new StringBuilder();
            // Along a floor's far edge: only there has a window a place in the wall's stead.
            var top = RundBare(_field + new Vector3(8f, 0f, 12f)) + Vector3.up * 0.25f;
            RundFloorLine(records, floorId, top);
            RundLine(records, wallId, "wall", top + new Vector3(0f, 0f, 2f), 0f, 4f, 4f, 0.25f);
            var ready = new Outcome();
            yield return RundPlant(what, records, ready);
            if (!ready.Ok) yield break;
            var slot = RundMap().For(piece.Key).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == wallId);
            Check($"{what}: its wall offers a place", slot != null);
            if (slot == null) yield break;
            var made = new List<string>();
            yield return PieceInto(p, piece.Key, slot, made, what + ", the Back Door");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(2f);
            Check($"{what}: the Back Door is in the wall", made.Count > 0);
            if (made.Count == 0) yield break;
            string door = made[0];

            // A window over it, from the hand: not refused because of the door it replaces.
            var over = RundMap().For("wall.window").FirstOrDefault(s => s.Taken == wallId);
            Check($"{what}: a window goes over the doorway", over != null);
            if (over == null) yield break;
            var holding = new Outcome();
            yield return RundHold(p, "wall.window", holding);
            if (!holding.Ok) yield break;
            var aimed = new Outcome();
            yield return AimAt(p, over, top, aimed);
            Check($"{what}: the window in the hand stands in the doorway's place", aimed.Ok, aimed.Detail);
            if (!aimed.Ok) yield break;
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(2f);
            _store.Flush();
            var wall = RunaItem(wallId);
            Check($"{what}: the wall is a window wall and the door's record is gone", wall?.Key == "wall.window" && RunaItem(door) == null,
                $"wall '{wall?.Key}', door's record {(RunaItem(door) == null ? "gone" : "there")}; '{NotifyText(LocalPc(), "Upper center")}'");
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            var undone = new Outcome();
            yield return RunaStep(p, true, undone);
            var stands = new Outcome();
            yield return RunaWait(() => RundLive(door) is ModWorldObject d && !d.IsHeld && RundLive(wallId) != null, 30f, "the door again", stands);
            _store.Flush();
            Check($"{what}: one undo brings the wall and the door back", undone.Ok && stands.Ok && RunaItem(door) != null && RunaItem(wallId)?.Key != "wall.window",
                $"{undone.Detail}; wall '{RunaItem(wallId)?.Key}'");
            if (!stands.Ok) yield break;
            yield return Wait(2f);

            var leaf = RundLive(door).GameObject.GetComponentsInChildren<Collider>()
                .FirstOrDefault(c => c.enabled && !c.isTrigger && c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic);
            Check($"{what}: the door's leaf is solid and has a body that moves", leaf != null);
            if (leaf == null) yield break;
            var record = RunaItem(door);
            var at = RundPoint(record.Pos);
            var shut = DoorTurned(record.Rot);
            var middle = leaf.bounds.center;
            var gongs = new ModWorldObject[2];
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                Overlay.Take(GongKey, middle + Vector3.up * (6f + 4f * i), Quaternion.identity, (r, o) => gongs[n] = o);
                yield return RunaWait(() => gongs[n] != null && gongs[n].IsReady, 22f, "a Gong to take");
                Check($"{what}: a Gong is taken", gongs[n] != null);
                if (gongs[n] == null) yield break;
            }
            using (var log = new LogCapture(true))
            {
                // Both in one frame, and measured in it: no physics step has pushed the leaf yet.
                var answers = new List<ModRespawnResult>();
                var depths = new float[2];
                for (int i = 0; i < 2; i++)
                {
                    // Either side of the door's pivot as well, by which loading orders them: then one comes back after it.
                    var to = new Vector3(at.x + (i == 0 ? -0.9f : 0.9f), at.y + 0.5f, middle.z + (i == 0 ? -0.15f : 0.15f));
                    Overlay.Move(gongs[i], to, Quaternion.identity, answers.Add, _ => true, p);
                    foreach (var c in gongs[i].GameObject.GetComponentsInChildren<Collider>())
                        if (c.enabled && !c.isTrigger && Physics.ComputePenetration(c, c.transform.position, c.transform.rotation,
                                leaf, leaf.transform.position, leaf.transform.rotation, out _, out float depth))
                            depths[i] = Mathf.Max(depths[i], depth);
                }
                Check($"{what}: the test's: both Gongs are in the leaf, over 0.05 m", depths.All(d => d > 0.05f), $"{depths[0]:F2} m and {depths[1]:F2} m" + (depths.All(d => d > 0.05f) ? "" : "; they don't touch"));
                Check($"{what}: both Gongs are put down beside the door", answers.Count == 2 && answers.All(r => r == ModRespawnResult.Done),
                    $"{string.Join(", ", answers)}; '{NotifyText(LocalPc(), "Upper center")}'");
                Check($"{what}: the log says a thing stands beside a door of ours", log.Lines.Any(l => l.Contains("stands beside a door of ours")));
            }
            yield return Wait(2f);
            var gongIds = gongs.Select(Overlay.IdFor).ToArray();
            var all = new[] { door, gongIds[0], gongIds[1] };
            _store.Flush();
            Check($"{what}: the three are in the file", all.All(id => id != null && RunaItem(id) != null));
            if (!all.All(id => id != null && RunaItem(id) != null)) yield break;
            string Places() => string.Join(" ", all.Select(id => RunaItem(id)).Select(r => r == null ? "gone" : RundPoint(r.Pos).ToString("F3") + DoorTurned(r.Rot).eulerAngles.ToString("F1")));
            string before = Places();

            yield return DoorOnFoot();
            var away = new Outcome();
            yield return Travel(CouchAt.x, CouchAt.z, () => Ground(CouchAt.x, CouchAt.z), away);
            var gone = new Outcome();
            if (away.Ok) yield return Until(() => all.All(id => RundLive(id) == null), 40f, gone);
            Check($"{what}: far away, all three are taken away", gone.Ok, away.Ok ? $"{all.Count(id => RundLive(id) != null)} still there after 40 s" : away.Detail);
            bool Stands(string id) => RundLive(id) is ModWorldObject o && !o.IsHeld;
            var got = new Outcome();
            // Refused and let through only if a Gong comes after the door: without that line the round proves nothing.
            using (var log = new LogCapture(true))
            {
                var back = new Outcome();
                yield return RunaField(back);
                if (!back.Ok) yield break;
                yield return RunaWait(() => all.All(Stands), 45f, "the door and both Gongs", got);
                Check($"{what}: the test's: a Gong came back after the door", log.Lines.Any(l => l.Contains("stands beside a door of ours")));
            }
            Check($"{what}: back, the door and both Gongs stand", got.Ok, $"{all.Count(Stands)} of 3 stand, {all.Count(id => RundLive(id) != null)} made");
            if (!got.Ok) yield break;
            _store.Flush();
            Check($"{what}: their records are as they were", Places() == before, $"{before} before, {Places()} after");

            // The Gongs are 3.2 m wide and stand across the doorway: they go before anyone walks through it.
            foreach (string id in gongIds) Check($"{what}: a Gong is deleted", Overlay.Delete(RundLive(id)));
            // Longer than elsewhere: DoorWalked takes how the leaf is now for shut, and the Gongs may have pushed it.
            yield return Wait(5f);
            yield return DoorOnFoot();
            yield return DoorWalked(door, wallId, piece, what + ", the door", 1f);
        }
    }
}
