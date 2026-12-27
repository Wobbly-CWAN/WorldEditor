// The ready-made small house. It's taken, turned, put down, coloured and deleted through build mode,
// its windows and the delete question; reflection only reads which objects MapOverlay has built, writes many records
// into the file, and fakes a guest.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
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
        private const string HouseName = "Small house";
        private const string ShapeObjectName = "MapOverlay ";
        private const float InnerFace = 3.875f;   // of the house's walls, from its middle

        private sealed class ShapeRec { public string Id, Key, Colour, Group; }

        // ------------------------------------------------------------------ helpers

        /// <summary>The built shapes that are in the file.</summary>
        private static List<ModWorldObject> Parts() =>
            ((Dictionary<ModWorldObject, string>)OverlayField("ShapeRecords").GetValue(null)).Keys.Where(o => o.IsValid).ToList();

        private static string RecordIdOf(ModWorldObject o) => ((Dictionary<ModWorldObject, string>)OverlayField("ShapeRecords").GetValue(null))[o];

        private static int ShapeObjects() =>
            UnityEngine.Object.FindObjectsOfType<MeshFilter>().Count(m => m.gameObject.name.StartsWith(ShapeObjectName, StringComparison.Ordinal));

        private List<ShapeRec> ShapeRecs()
        {
            _store.Flush();
            Func<string, string, string> field = (record, name) => Regex.Match(record, "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
            return Regex.Matches(FileText(), "\\{[^{}]*\"kind\"\\s*:\\s*\"shape\"[^{}]*\\}").Cast<Match>()
                .Select(m => new ShapeRec { Id = field(m.Value, "id"), Key = field(m.Value, "key"), Colour = field(m.Value, "colour"), Group = field(m.Value, "group") })
                .ToList();
        }

        private string ShapeState() => $"{Overlay.ShapeCount} shape record(s), {Parts().Count} built, {ShapeObjects()} object(s)";

        private static string MeshName(ModWorldObject o) => o.GameObject.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "";

        private static ModWorldObject PartOf(string name, IEnumerable<ModWorldObject> of = null) => (of ?? Parts()).FirstOrDefault(o => Overlay.NameOf(o) == name);

        private static Vector3 InHouse(Transform house, float x, float y, float z) => house.position + house.rotation * new Vector3(x, y, z);

        private static Vector3 Local(Transform house, Vector3 world) => Quaternion.Inverse(house.rotation) * (world - house.position);

        /// <summary>The part whose pivot is nearest to that place in the house.</summary>
        private static ModWorldObject PartAt(Transform house, float x, float y, float z) =>
            Parts().OrderBy(o => Vector3.Distance(o.GameObject.transform.position, InHouse(house, x, y, z))).FirstOrDefault();

        /// <summary>A place on the ground beside the house, for a character to stand on.</summary>
        private static Vector3 Outside(Transform house, float x, float z) => OnGround(InHouse(house, x, 0f, z));

        private static IEnumerator Watching(IEnumerator e, Action each)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(e);
            try
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                    yield return top.Current;
                    each();
                }
            }
            finally
            {
                while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose();
            }
        }

        /// <summary>The builder's character at <paramref name="stand"/>, flying.</summary>
        private IEnumerator BuildFrom(Vector3 stand, Outcome result)
        {
            yield return EndCamera();
            yield return OverField(stand, result);
        }

        /// <summary>Y, "Small house", turned by taps, aimed at the place and put down. Ok: the player's hands are empty again.</summary>
        private IEnumerator PlaceHouse(ModPlayer p, Vector3 target, Outcome result, int turns = 0)
        {
            var got = new Outcome();
            yield return TakeNew(p, HouseName, got);
            result.Ok = false;
            var held = BuildMode.HeldBy(p);
            if (held == null) { result.Detail = "nothing held"; yield break; }
            for (int i = 0; i < turns; i++) yield return Tap(p, ModFlyButton.TurnRight);
            yield return PutNew(p, target);
            yield return Wait(1f);
            result.Ok = BuildMode.HeldBy(p) == null;
            result.Detail = $"held {Named(BuildMode.HeldBy(p))}, shows '{NotifyText(LocalPc(), "Upper center")}', {ShapeState()}";
        }

        /// <summary>From outside the door (the house's +z side) through the doorway, so walls don't stop the camera.</summary>
        private IEnumerator FlyInside(ModPlayer p, Transform house)
        {
            yield return FlyTo(p, InHouse(house, -2f, 1.8f, 7f));
            yield return FlyTo(p, InHouse(house, -2f, 1.8f, 2f));
            yield return FlyTo(p, InHouse(house, 1f, 1.8f, 2f));
        }

        /// <summary>A new piece from the window, put down where the camera looks. Null when it didn't come or stayed held.</summary>
        private IEnumerator PutPiece(ModPlayer p, string name, Vector3 target, Action<ModWorldObject> done)
        {
            var got = new Outcome();
            yield return TakeNew(p, name, got);
            var o = BuildMode.HeldBy(p);
            if (o == null) { done(null); yield break; }
            yield return PutNew(p, target);
            done(BuildMode.HeldBy(p) == null && o.IsValid ? o : null);
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
        }

        private IEnumerator DeleteNewPieces()
        {
            float t0 = Time.realtimeSinceStartup;
            while (NewRecords().Count > 0 && Time.realtimeSinceStartup - t0 < 120f)
            {
                foreach (var c in NewRecords()) Overlay.Delete(c);
                yield return Wait(1.5f);
            }
        }

        private readonly List<ModWorldObject> _useLeft = new List<ModWorldObject>();   // UseFile couldn't delete these yet

        /// <summary>Puts this text in the store and reads it again, as after a world load, with every spawned thing removed.</summary>
        private bool UseFile(string text)
        {
            bool saved = _store.Save(text);
            _store.Flush();
            // Unloaded without its world, the store forgets its pieces and leaves them standing: they're removed here.
            var ours = NewOnes();
            StoreDo("UnloadNow");
            foreach (var o in ours)
                if (o.IsValid && !o.Delete()) _useLeft.Add(o);   // made in this frame: RunbEmpty tries again
            StoreDo("LoadNow");
            return saved;
        }

        private static string WithRecords(string text, StringBuilder records)
        {
            int end = text.LastIndexOf(']');   // of the item list
            bool empty = text.Substring(0, end).TrimEnd().EndsWith("[", StringComparison.Ordinal);
            return text.Substring(0, end) + (empty || records.Length == 0 ? "" : ",") + records + text.Substring(end);
        }

        private static string Numbers(params float[] values) => string.Join(",", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture)).ToArray());

        private static void AddWall(StringBuilder to, int i, Vector3 at)
        {
            if (to.Length > 0) to.Append(',');
            to.Append("{\"id\":\"st-shape-").Append(i).Append("\",\"kind\":\"shape\",\"key\":\"wall\",\"name\":\"Wall\",\"pos\":[")
                .Append(Numbers(at.x, at.y, at.z)).Append("],\"rot\":[0,0,0,1],\"size\":[4,4,0.25],\"colour\":\"yellow\",\"group\":\"st-many\"}");
        }

        /// <summary>Walls 4.5 m apart round a place, none within 8 m of it.</summary>
        private static StringBuilder WallsRound(Vector3 middle, int count)
        {
            var records = new StringBuilder();
            int made = 0;
            for (int ring = 0; made < count && ring < 60; ring++)
                for (int x = -ring; x <= ring && made < count; x++)
                    for (int z = -ring; z <= ring && made < count; z++)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(z)) != ring) continue;
                        var at = new Vector3(x * 4.5f, 0f, z * 4.5f);
                        if (at.magnitude < 8f) continue;
                        AddWall(records, made++, middle + at);
                    }
            return records;
        }

        private sealed class FrameTimes { public float Average, Longest; public int Count; public string Spent; }

        private static IEnumerator Measure(FrameTimes into, float seconds = 5f)
        {
            yield return Wait(1f);
            float total = 0f;
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime * 1000f;
                into.Count++;
                total += dt;
                into.Longest = Mathf.Max(into.Longest, dt);
            }
            into.Average = total / Mathf.Max(1, into.Count);
        }

        // ------------------------------------------------------------------ the section

        private IEnumerator HouseChecks()
        {
            Action<ModWorldObject> count = o => _appeared++;
            ModWorldObjects.Appeared += count;
            var sky = SaveSky();
            int vsync = QualitySettings.vSyncCount, frameRate = Application.targetFrameRate;
            try
            {
                ComputeMask();
                yield return Home();
                var reached = new Outcome();
                yield return ReturnNew(reached);
                if (!reached.Ok) yield break;
                _field = OnGround(LocalPc().GetPlayerTransform().position - Vector3.up * HipsUp);
                SetWeather(FindWeathers("house").Clear);
                yield return SetHour(90f);
                Check("house: starts with no building part", Overlay.ShapeCount == 0 && ShapeObjects() == 0, ShapeState());

                yield return Guard("house: taken and put down", HousePlace(), 300f);
                yield return Guard("house: walked into", HouseWalk(), 200f);
                yield return Guard("house: a couch inside", HouseCouch(), 200f);
                yield return Guard("house: a chair where a wall goes", HouseBlocked(), 250f);
                yield return Guard("house: a wall put back with a chair in its place", HousePutBack(), 200f);
                yield return Guard("house: one wall coloured", HouseColour(), 200f);
                yield return Guard("house: pictures", HousePictures(), 250f);
                yield return Guard("house: far away and back, and a world reload", HouseReloads(), 500f);
                yield return Guard("house: two players, and a guest", HouseTwo(), 300f);
                // Whatever that section came to.
                Hook("PretendGuest").SetValue(null, false);
                yield return DropJoinedPlayers();
                yield return Guard("house: deleting", HouseDelete(), 250f);
                yield return Guard("house: 2000 shapes", HouseMany(), 400f);
            }
            finally
            {
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = frameRate;
                Hook("PretendGuest").SetValue(null, false);
                Safely("house", () => _probeCamera?.Stop());
                _probeCamera = null;
                foreach (var p in Net.LocalPlayers.ToList()) BuildMode.CameraOf(p)?.Stop();
                Safely("house", () => RestoreSky(sky));
                ModWorldObjects.Appeared -= count;
            }
            yield return DropJoinedPlayers();
            yield return DeleteNewPieces();
            Check("house: nothing built is left at the end", Overlay.ShapeCount == 0 && ShapeObjects() == 0 && NewRecords().Count == 0, $"{ShapeState()}, {NewState()}");
        }

        private Vector3 HouseSpot => OnGround(_field + new Vector3(0f, 0f, 14f));

        private IEnumerator HousePlace()
        {
            var p = Player(0);
            var begun = new Outcome();
            yield return BuildFrom(_field, begun);
            if (!begun.Ok) yield break;
            var got = new Outcome();
            yield return TakeNew(p, HouseName, got);
            var o = BuildMode.HeldBy(p);
            Check("house: Y, 'Small house' hangs it in front of the player, without colliders and not yet in the file",
                got.Ok && o != null && o.IsPlain && o.IsHeld && !Solid(o) && Overlay.NameOf(o) == HouseName && Overlay.ShapeCount == 0, $"held {Named(o)}, {ShapeState()}");
            if (o == null) yield break;
            var rows = KitProbe.Rows(p);
            Info($"[house] held: hints [{KitProbe.FlyHints(p)}], rows {Rows(p)}");
            var target = HouseSpot;
            yield return LookAt(p, target);
            yield return Wait(0.8f);
            float y = o.GameObject.transform.position.y;
            yield return Tap(p, ModFlyButton.Raise);
            yield return Wait(0.6f);
            float raised = o.GameObject.transform.position.y - y;
            yield return Tap(p, ModFlyButton.Lower);
            var before = o.GameObject.transform.rotation;
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return Wait(0.6f);
            float turned = Quaternion.Angle(before, o.GameObject.transform.rotation);
            yield return Tap(p, ModFlyButton.TurnLeft);
            yield return Wait(0.6f);
            Check("house: it goes up and down and turns with the usual buttons", Mathf.Abs(raised - 0.1f) < 0.03f && Mathf.Abs(turned - 45f) < 3f,
                $"up {raised:F2} m, turned {turned:F0} deg");
            yield return Shot("house-held");
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(1.5f);
            var parts = Parts();
            var records = ShapeRecs();
            var names = parts.Select(Overlay.NameOf).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
            Check("house: put down, it is ten parts of one group, the house object is gone and the hands are empty",
                BuildMode.HeldBy(p) == null && records.Count == 10 && records.Select(r => r.Group).Distinct().Count() == 1 && records[0].Group != ""
                    && parts.Count == 10 && ShapeObjects() == 10 && GameObject.Find(ShapeObjectName + "kit.house") == null
                    && names.Count == 5 && PartOf("Floor") != null && PartOf("Roof") != null && PartOf("Doorway") != null
                    && parts.Count(x => Overlay.NameOf(x) == "Wall") == 4 && parts.Count(x => Overlay.NameOf(x) == "Window") == 3
                    && parts.All(x => x.IsFixed && !x.IsHeld && Solid(x)),
                $"shows '{NotifyText(LocalPc(), "Upper center")}', [{string.Join(", ", names.Select(n => n.Value + " " + n.Key).ToArray())}], {ShapeState()}");
        }

        private IEnumerator HouseWalk()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a floor to walk on", false, ShapeState()); yield break; }
            var house = floor.GameObject.transform;
            BuildMode.CameraOf(Player(0))?.Stop();

            yield return Put(Outside(house, -2f, 7f), InHouse(house, -2f, 0f, 0f));
            yield return WalkTowards(InHouse(house, -2f, 0f, 1f), 6f);
            var at = Local(house, Hips());
            Check("house: a character walks in through the doorway", at.z < 3f && Mathf.Abs(at.x) < 3.9f && at.y > 0f, $"hips at {at:F2} in the house");

            yield return Put(InHouse(house, -2f, 0f, -2f), InHouse(house, -2f, 0f, -8f));
            float deepest = 0f;
            yield return Watching(WalkTowards(InHouse(house, -2f, 0f, -8f), 2f), () => deepest = Mathf.Min(deepest, Local(house, Hips()).z));
            Check("house: walking against a wall for 2 s doesn't get through", deepest >= -4.225f && deepest <= -3.2f, $"hips reached {deepest:F2}; the wall's outer face is at -4.13");

            yield return Put(InHouse(house, 0f, 0f, 0f), InHouse(house, 0f, 0f, 4f));
            yield return Wait(1.5f);
            float low = float.MaxValue, high = float.MinValue, t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f)
            {
                float h = Local(house, Hips()).y;
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
                yield return null;
            }
            Check("house: standing on the floor for 3 s the height is steady", high - low <= 0.05f && low > 0.2f, $"hips {low:F3} to {high:F3} m above the floor");
        }

        private IEnumerator HouseCouch()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a house for the couch", false, ShapeState()); yield break; }
            var house = floor.GameObject.transform;
            var p = Player(0);
            var begun = new Outcome();
            yield return BuildFrom(Outside(house, -2f, 8f), begun);
            if (!begun.Ok) yield break;
            yield return FlyInside(p, house);
            ModWorldObject couch = null;
            yield return PutPiece(p, "Couch 1", InHouse(house, 2.3f, 0.5f, -3.8f), o => couch = o);
            if (couch == null) { Check("house: a couch is put down inside, against the back wall", false, $"shows '{NotifyText(LocalPc(), "Upper center")}', {NewState()}"); yield break; }
            var box = couch.LocalBox;
            float back = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                back = Mathf.Min(back, Local(house, couch.GameObject.transform.position + couch.GameObject.transform.rotation * corner).z);
            }
            var forward = Quaternion.Inverse(house.rotation) * (couch.GameObject.transform.rotation * Vector3.forward);
            float off = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg % 90f;
            off = Mathf.Min(Mathf.Abs(off), 90f - Mathf.Abs(off));
            Check("house: a fixed couch is straightened to the wall and doesn't go into it", couch.IsFixed && off < 1f && back >= -InnerFace - 0.05f && back < -3.4f,
                $"its back at {back:F3} (the wall's face is at -{InnerFace}), {off:F1} deg off");
            yield return Shot("house-couch");
        }

        private IEnumerator HouseBlocked()
        {
            var p = Player(0);
            var target = OnGround(_field + new Vector3(-18f, 0f, 14f));
            var stand = OnGround(_field + new Vector3(-18f, 0f, 0f));
            var begun = new Outcome();
            yield return BuildFrom(stand, begun);
            if (!begun.Ok) yield break;
            var got = new Outcome();
            yield return TakeNew(p, HouseName, got);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("house: a second house is carried", false, ShapeState()); yield break; }
            yield return LookAt(p, target);
            yield return Wait(1f);
            var pivot = held.GameObject.transform.position;
            var turn = held.GameObject.transform.rotation;
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("house: Back on one never put down takes it away, with no record", !held.IsValid && Overlay.ShapeCount == 10 && ShapeObjects() == 10, ShapeState());

            // A loose chair where the back wall will be.
            var at = OnGround(pivot + turn * new Vector3(2f, 0f, -4f)) + Vector3.up * 0.3f;
            ModWorldObject chair = null;
            Overlay.Take(PrefabOf("Chair 1"), at, Quaternion.identity, (result, o) => chair = o);
            yield return Until(() => chair != null, 22f);
            var put = ModRespawnResult.Failed;
            if (chair != null) Overlay.Move(chair, at, Quaternion.identity, r => put = r);
            yield return Wait(1f);
            if (put != ModRespawnResult.Done || !Overlay.Loosen(chair)) { Check("house: a loose chair stands where the wall goes", false, $"put {put}, {NewState()}"); yield break; }
            yield return Wait(3f);
            var rest = chair.GameObject.transform.position;

            yield return BuildFrom(stand, begun);
            if (!begun.Ok) yield break;
            yield return TakeNew(p, HouseName, got);
            yield return PutNew(p, target);
            float moved = Vector3.Distance(chair.GameObject.transform.position, rest);
            Check("house: with a chair where a wall goes it isn't put down, says why, and the chair stays",
                BuildMode.HeldBy(p) != null && NotifyText(LocalPc(), "Upper center") == BuildMode.BlockedLine && moved < 0.05f && Overlay.ShapeCount == 10,
                $"held {Named(BuildMode.HeldBy(p))}, shows '{NotifyText(LocalPc(), "Upper center")}', chair moved {moved:F3} m, {ShapeState()}");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            var record = NewRecords().FirstOrDefault(c => c.Name == NameNow("Chair 1"));
            if (record != null) Overlay.Delete(record);
            yield return Wait(1f);
        }

        private string RecordText(string id)
        {
            _store.Flush();
            return Regex.Matches(FileText(), "\\{[^{}]*\\}").Cast<Match>().Select(m => m.Value).FirstOrDefault(v => v.Contains("\"" + id + "\""));
        }

        private IEnumerator HousePutBack()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a wall to put back", false, ShapeState()); yield break; }
            var house = floor.GameObject.transform;
            var p = Player(0);
            var wall = PartAt(house, -2f, 0f, -4f);
            string id = RecordIdOf(wall), record = RecordText(id);
            var place = wall.GameObject.GetComponentsInChildren<Collider>().First(c => !c.isTrigger && c.enabled).bounds;
            var begun = new Outcome();
            yield return BuildFrom(Outside(house, -2f, -10f), begun);
            if (!begun.Ok) yield break;
            var held = new Outcome();
            yield return PickUp(LocalPc(), p, wall, held);
            if (!held.Ok) { Check("house: the back wall is picked up", false, ShapeState()); yield break; }

            var at = InHouse(house, -2f, 0.6f, -4f);
            ModWorldObject chair = null;
            Overlay.Take(PrefabOf("Chair 1"), at, house.rotation, (result, o) => chair = o);
            yield return Until(() => chair != null, 22f);
            var put = ModRespawnResult.Failed;
            if (chair != null) Overlay.Move(chair, at, house.rotation, r => put = r);
            yield return Wait(1f);
            if (put != ModRespawnResult.Done || !Overlay.Loosen(chair)) { Check("house: a loose chair takes the wall's place", false, $"put {put}, {NewState()}"); yield break; }
            yield return Wait(3f);
            // It can fall or roll out of there, so it's put back right before the press: loose, and really in the wall's place.
            var body = chair.GameObject.GetComponentInChildren<Rigidbody>();
            if (body != null)
            {
                body.velocity = body.angularVelocity = Vector3.zero;
                body.position = at;
                body.rotation = house.rotation;
            }
            chair.GameObject.transform.SetPositionAndRotation(at, house.rotation);
            Physics.SyncTransforms();
            var chairs = chair.GameObject.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled).ToList();
            bool inTheWay = chairs.Any(c => c.bounds.Intersects(place));
            string where = $"chair at {(chairs.Count > 0 ? chairs[0].bounds.ToString("F2") : "no collider")}, wall's place {place.ToString("F2")}";
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(2f);
            Check("house: a wall put back with a loose chair in its place is solid at once, and its record is unchanged",
                inTheWay && BuildMode.HeldBy(p) == null && wall.IsValid && !wall.IsHeld && Solid(wall) && record != null && RecordText(id) == record,
                $"chair in the way {inTheWay}, held {wall.IsHeld}, solid {Solid(wall)}, record same {RecordText(id) == record}, {where}, {ShapeState()}");
            var loose = NewRecords().FirstOrDefault(c => c.Name == NameNow("Chair 1"));
            if (loose != null) Overlay.Delete(loose);
            yield return Wait(1f);
        }

        private IEnumerator HouseColour()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a house to colour", false, ShapeState()); yield break; }
            var house = floor.GameObject.transform;
            var p = Player(0);
            var begun = new Outcome();
            yield return BuildFrom(Outside(house, -2f, 9f), begun);
            if (!begun.Ok) yield break;
            yield return LookAt(p, InHouse(house, -3.4f, 2f, 4.125f));
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            var rows = KitProbe.Rows(p);
            var wanted = new[] { "Colour", "Fine tune position", "Fine tune rotation", "Delete", "Move whole building (10 parts)", "Colour whole building",
                "Delete whole building" };
            Check("house: X on a wall opens its window: Colour, fine tuning, Delete and the three for the whole building",
                KitProbe.Window(p)?.Title == "Doorway" && wanted.All(label => rows.Any(r => r.Label == label))
                    && !rows.Any(r => r.Label == "Physics" || r.Label == "Original look") && Fit(rows),
                $"window '{KitProbe.Window(p)?.Title}', {Rows(p)}; {Fits(rows)}");
            yield return Shot("house-window");

            var wall = PartAt(house, -2f, 0f, 4f);
            var others = Parts().Where(o => o != wall).ToDictionary(o => o, MeshName);
            bool set = Overlay.SetColour(wall, 1, "red");
            yield return Wait(1f);
            var records = ShapeRecs();
            var mine = records.FirstOrDefault(r => r.Id == RecordIdOf(wall));
            Check("house: one wall takes a colour, the others keep theirs, and the record has it",
                set && MeshName(wall).EndsWith("|red", StringComparison.Ordinal) && others.All(x => x.Key.IsValid && MeshName(x.Key) == x.Value)
                    && mine != null && mine.Colour == "red" && records.Count(r => r.Key == "wall.door" && r.Colour == "red") == 1
                    && records.Count(r => r.Colour == "yellow") == 7,
                $"set {set}, '{MeshName(wall)}', record {mine?.Colour}, {records.Count(r => r.Colour == "yellow")} yellow");
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
        }

        private IEnumerator HousePictures()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a house to photograph", false, ShapeState()); yield break; }
            var house = floor.GameObject.transform;
            var p = Player(0);
            var weathers = FindWeathers("house");
            var begun = new Outcome();
            yield return BuildFrom(Outside(house, -2f, 8f), begun);
            if (!begun.Ok) yield break;
            yield return FlyInside(p, house);
            ModWorldObject lamp = null;
            yield return PutPiece(p, "Jelly Lamp", InHouse(house, -2.5f, 0.1f, -2.5f), o => lamp = o);
            Info($"[house] lamp inside: {Named(lamp)}");
            BuildMode.CameraOf(p)?.Stop();
            yield return Put(Outside(house, 12f, 12f), house.position);

            yield return Look("house", InHouse(house, 9f, 5f, 14f), InHouse(house, 0f, 2f, 0f), 2f);
            yield return Picture("house-outside");
            var eye = InHouse(house, -2.5f, 2.4f, 3f);
            var corner = InHouse(house, 1f, 0.8f, -3.5f);
            yield return Look("house", eye, corner, 2f);
            yield return Picture("house-inside-day");
            yield return SetHour(270f);
            yield return Look("house", eye, corner, 3f);
            yield return Picture("house-inside-night-lamp");
            yield return SetHour(90f);
            SetWeather(weathers.Heavy);
            yield return Look("house", eye, corner, 10f);
            yield return Picture("house-rain-inside");
            yield return Look("house", InHouse(house, 9f, 5f, 14f), InHouse(house, 0f, 2f, 0f), 3f);
            yield return Picture("house-rain-outside");
            SetWeather(weathers.Clear);
            yield return EndCamera();
        }

        private Dictionary<string, string> Colouring() => Parts().ToDictionary(RecordIdOf, MeshName);

        private IEnumerator SameHouse(Dictionary<string, string> was, string when)
        {
            yield return WaitFor(() => Parts().Count >= was.Count, 45f);
            yield return Wait(2f);
            var now = Parts();
            var differ = was.Where(x => !now.Any(o => RecordIdOf(o) == x.Key && MeshName(o) == x.Value)).Select(x => x.Value).ToList();
            Check($"house: {when}, the same {was.Count} parts are there once each, in their colours",
                now.Count == was.Count && ShapeObjects() == was.Count && Overlay.ShapeCount == was.Count && differ.Count == 0,
                $"{differ.Count} differ [{string.Join(", ", differ.ToArray())}], {ShapeState()}");
        }

        private IEnumerator HouseReloads()
        {
            var was = Colouring();
            if (was.Count != 10) { Check("house: all ten are there before going away", false, ShapeState()); yield break; }
            yield return EndCamera();
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            var gone = new Outcome();
            yield return Until(() => ShapeObjects() == 0, 40f, gone);
            Check("house: far away, nothing of it is built", gone.Ok && Parts().Count == 0 && Overlay.ShapeCount == 10, ShapeState());
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return SameHouse(was, "after going far away and back");
            yield return ReloadWorld(reached);
            if (!reached.Ok) { Check("house: the world reloads", false); yield break; }
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            yield return SameHouse(was, "after a world reload");
            var floor = PartOf("Floor");
            if (floor == null) yield break;
            var house = floor.GameObject.transform;
            yield return Look("house", InHouse(house, 4f, 3.5f, 10f), InHouse(house, -0.5f, 1.8f, 0f), 2f);
            yield return Picture("house-after-reload");
            yield return EndCamera();
        }

        private static readonly Vector3 SecondReach = new Vector3(0f, 0f, 14f);   // from player 2 to their house

        /// <summary>Where player 2 stands, so that nothing of the world is where their house goes (a fire extinguisher was).</summary>
        private Vector3 SecondSpot()
        {
            int mask = (_mask | LayerMask.GetMask("Default", "DynamicObject", "Vehicle", "Building")) & ~LayerMask.GetMask("Terrain");
            var tries = new[] { new Vector3(24f, 0f, 0f), new Vector3(36f, 0f, 0f), new Vector3(-36f, 0f, 0f), new Vector3(24f, 0f, 24f), new Vector3(-36f, 0f, 24f), new Vector3(48f, 0f, 0f) };
            foreach (var off in tries)
            {
                var at = OnGround(_field + off + SecondReach);
                var inside = Physics.OverlapBox(at + Vector3.up * 2.35f, new Vector3(4.5f, 2.2f, 4.5f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore)
                    .FirstOrDefault(c => !Ignored(c));
                if (inside == null) { Info($"[house] player 2's house goes to {at:F1}: nothing there"); return _field + off; }
                Info($"[house] {at:F1} isn't free for player 2's house: {inside.transform.root.name} / {inside.name}");
            }
            Info("[house] no place found free for player 2's house; taking the first");
            return _field + tries[0];
        }

        private IEnumerator HouseTwo()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a house for two players", false, ShapeState()); yield break; }
            var first = ShapeRecs().Select(r => r.Group).First();
            var house = floor.GameObject.transform;
            var wall = PartAt(house, -2f, 0f, -4f);
            yield return EndCamera();
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("house: a second local player joins and has a character", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var p = Player(0);
            var p2 = Player(1);
            yield return StandUp(LocalPc(), _field, _field + Vector3.forward);
            var theirs = SecondSpot();
            yield return StandUp(LastJoined, OnGround(theirs), OnGround(theirs + SecondReach));
            var one = new Outcome();
            var two = new Outcome();
            yield return Begin(p, one);
            yield return Begin(p2, two);
            if (!one.Ok || !two.Ok) yield break;
            var got = new Outcome();
            yield return TakeNew(p, HouseName, got);
            bool carried = got.Ok;
            yield return TakeNew(p2, HouseName, got);
            Check("house: two players carry a house each", carried && got.Ok, $"player 1 {carried}, player 2 {got.Ok}, {ShapeState()}");
            yield return FlyTo(p2, OnGround(theirs) + Vector3.up * 5f);
            yield return PutNew(p2, OnGround(theirs + SecondReach));
            yield return Wait(1f);
            yield return Shot("house-split");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("house: player 2 puts theirs down while player 1 builds", BuildMode.HeldBy(p2) == null && Parts().Count == 20 && ShapeObjects() == 20
                    && ShapeRecs().Select(r => r.Group).Distinct().Count() == 2,
                $"player 2 holds {Named(BuildMode.HeldBy(p2))}, shows '{NotifyText(LastJoined, "Upper center")}', {ShapeState()}");

            var gone = new Outcome();
            yield return Guest(p, gone);
            bool deleted = Overlay.DeleteGroup(wall), coloured = Overlay.SetColour(wall, 1, "red");
            yield return Wait(1f);
            Check("house: with a guest nothing of it can be changed, and it stays",
                gone.Ok && !Flying(p2) && Overlay.WhyNot == OfflineLine && !deleted && !coloured && Parts().Count == 20 && Overlay.ShapeCount == 20,
                $"left {gone.Ok}, delete {deleted}, colour {coloured}, {ShapeState()}");
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);

            // ---- a guest joins while the house is carried ----
            var again = new Outcome();
            yield return Begin(p, again);
            if (!again.Ok) yield break;
            yield return TakeNew(p, HouseName, got);
            var held = BuildMode.HeldBy(p);
            if (held == null) { Check("house: a house is carried when the guest joins", false, ShapeState()); yield break; }
            yield return Guest(p, gone);
            Check("house: a guest joins while it is carried: it is taken away, nothing is recorded, and the player is told why",
                gone.Ok && BuildMode.HeldBy(p) == null && !held.IsValid && Overlay.ShapeCount == 20 && ShapeRecs().Count == 20 && ShapeObjects() == 20
                    && NotifyText(LocalPc(), "Upper center") == OfflineLine,
                $"left {gone.Ok}, valid {held.IsValid}, shows '{NotifyText(LocalPc(), "Upper center")}', {ShapeState()}");
            Hook("PretendGuest").SetValue(null, false);
            yield return Wait(1f);
            yield return DropJoinedPlayers();
            yield return Wait(2f);
            var other = Parts().FirstOrDefault(o => ShapeRecs().Any(r => r.Id == RecordIdOf(o) && r.Group != first));
            if (other != null) Overlay.DeleteGroup(other);
            yield return Wait(1f);
            Check("house: the second house goes as a group and the first stays", other != null && Parts().Count == 10 && ShapeRecs().All(r => r.Group == first), ShapeState());
        }

        private IEnumerator HouseDelete()
        {
            var floor = PartOf("Floor");
            if (floor == null) { Check("house: there is a house to delete", false, ShapeState()); yield break; }
            var house = floor.GameObject.transform;
            var p = Player(0);
            var couch = NewOf(PrefabOf("Couch 1"));
            var begun = new Outcome();
            yield return BuildFrom(Outside(house, -2f, 9f), begun);
            if (!begun.Ok) yield break;
            yield return LookAt(p, InHouse(house, 0.7f, 2f, 4.125f));
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            var title = KitProbe.Window(p)?.Title;
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            bool prompted = PromptButton(DeleteQuestion.Keep) != null;
            Check("house: 'Delete' on a wall takes only that wall, without asking",
                title == "Window" && pressed && !prompted && Parts().Count == 9 && ShapeRecs().Count == 9 && ShapeObjects() == 9 && KitProbe.Window(p) == null,
                $"window '{title}', pressed {pressed}, asked {prompted}, {ShapeState()}");
            var asked = new Outcome();

            yield return LookAt(p, InHouse(house, -3.4f, 2f, 4.125f));
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            pressed = KitProbe.Press(p, "Delete whole building");
            yield return Wait(0.5f);
            yield return Shot("house-delete-all");
            // The couch stands in the house, so the question offers to leave it.
            yield return RundAnswerPrompt(new[] { "Keep it", "Building and furniture", "Only the building" }, 2, asked, "All 9 parts go.");
            yield return Wait(1f);
            Check("house: 'Delete whole building' asks, and 'Only the building' takes the nine left; the couch stays",
                pressed && asked.Ok && Parts().Count == 0 && ShapeRecs().Count == 0 && ShapeObjects() == 0 && KitProbe.Window(p) == null && couch != null && couch.IsValid,
                $"pressed {pressed}, asked {asked.Ok} {asked.Detail}, couch {Named(couch)}, {ShapeState()}");
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(0.5f);
        }

        private IEnumerator HouseMany()
        {
            yield return EndCamera();
            yield return DeleteNewPieces();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var reached = new Outcome();
            yield return LeaveNew(reached);
            if (!reached.Ok) yield break;
            var before = new FrameTimes();
            yield return Measure(before);
            yield return ReturnNew(reached);
            if (!reached.Ok) yield break;
            _store.Flush();
            var clean = CleanText();
            try
            {
                var text = WithRecords(clean, WallsRound(_field, 2000));
                var watch = Stopwatch.StartNew();
                bool saved = UseFile(text);
                Info($"[house] 2000 walls: saved and read in {watch.Elapsed.TotalMilliseconds:F0} ms");
                var records = BuiltShapes();
                float t0 = Time.realtimeSinceStartup, longest = 0f;
                yield return null;
                while (records.Count < 2000 && Time.realtimeSinceStartup - t0 < 60f)
                {
                    yield return null;
                    longest = Mathf.Max(longest, Time.unscaledDeltaTime * 1000f);
                }
                float took = Time.realtimeSinceStartup - t0;
                Check("house: 2000 shapes are all there within 5 s, no frame over 50 ms while loading",
                    saved && records.Count == 2000 && took <= 5f && longest < 50f, $"{records.Count} after {took:F1} s, longest frame {longest:F1} ms");
                yield return Look("house", _field + new Vector3(0f, 60f, -130f), _field, 2f);
                var near = new FrameTimes();
                yield return Measure(near);
                Info($"[house] frame in front of 2000 shapes: average {near.Average:F2} ms, longest {near.Longest:F1} ms");
                yield return Picture("house-2000-walls");
                yield return EndCamera();
                yield return LeaveNew(reached);
                if (!reached.Ok) yield break;
                yield return WaitFor(() => records.Count == 0, 60f);
                var after = new FrameTimes();
                yield return Measure(after);
                Check("house: far away from them again none is built", records.Count == 0, $"{records.Count} still built");
                // Only logged: the same spot with nothing built has measured 13 to 59 ms.
                Info($"[house] far away, frame before {before.Average:F2} ms, after {after.Average:F2} ms");
            }
            finally
            {
                UseFile(clean);
            }
        }
    }
}
