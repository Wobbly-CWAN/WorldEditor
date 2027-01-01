// s:looks, version 0.4.0: what friends without mods see of the things that are for looks (Map Overlay's CatalogueItem.Shown).
// Two PCs: the host is this self-test ([SelfTest] NetRole = host), the other PC runs the plain-game helper of s:far, which
// obeys banners ("WS2 <seq> <word> <delay>") and logs what it has. Words: "rund mods:build s:looks". 74 records in rows 8 m
// apart on the open ground: the ten house walls, the other 62 shown things, and two walls whose record carries a colour and a
// size (a standing thing of the game takes neither, so they must come out as the others). The host then tries to break
// everything, picks the walls up and puts them back, and the guest walks at the walls and through the doorways.
// RunDFar.cs holds the network test's host hooks and calls LooksBeforeJoin and LooksCases for the word s:looks.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string LooksWord = "s:looks";

        // How far a prefab reaches below its pivot, where that's over 0.2 m: its record stands that much higher.
        private static readonly Dictionary<string, float> LooksLift = new Dictionary<string, float>
        {
            { "8890ab55a955ca9488704edcba81e4ef", 0.3f },   // MachineLight
            { "b0d7892cb5b673243b1ea4667af138ae", 0.3f },   // FlipPipes_Platform
            { "044de17b256beef41ace934b011ac0e4", 1.66f },   // BankVaultDoor
            { "3cae3ddfb17fc5e4ab2c61fafe5b273c", 0.53f },   // TempleSymbol_Button
            { "c29316f84424a6a4785e4e902d9f34ac", 1.38f },   // WeatherDome
            { "8492ee521494c724b9c4057a17428c92", 2.04f },   // WeatherMachine_Pipes_Animated
            { "aa408974855dc4a468cbedc14d5a1ae7", 0.94f },   // Sign_WaterTaxi
            { "512e71f15abbc184a837aec685d260de", 4.21f },   // Temple_StoneDoor
            { "24803802f103d754ba7917a4a44d991e", 8.04f },   // Spiderweb Breakable
            { "b1d290e5207efe34bbda580266f6a92c", 1.37f },   // WeatherBalloon
            { "bb5c7cf6822fb9b49a3f999a81539dc0", 4.52f },   // Amethyst_CrystalWall
            { "a785e4c31d6e4494b9971f794313dfee", 4.52f },   // Jade_CrystalWall
            { "705f2d0a42a244c41bc6c093a31184d8", 4.52f },   // Ruby_CrystalWall
            { "b3950a1685d52a942952864e63076c44", 4.52f },   // Saphire_CrystalWall
            { "be2c8fd75f58b99459f9b227f961df05", 1.89f },   // LumberTree
            { "94620ce4f5a253c4e904f2d356f413c5", 0.55f },   // Brown_FallingPlatform
            { "dff43b15c0a68624bb94bb9a7d3fb761", 1.25f },   // Falling_Platform
            { "bfe6b817f356e7b4eaaed934b24cfb49", 0.4f },   // Dream_cloud_falling
            { "718043cd0a71b994d93b7a5c2449c28f", 0.6f },   // Temple_FallingFloor_Unstable
            { "70f52ed7be26b8f47954173e6cd6fe92", 10.44f },   // Axe
            { "3fa864eeff6e6be4b92205b874d30a2b", 0.3f },   // 4_Green_ShoppingBasket
            { "719be44615c32f0459b204849a970e8b", 0.3f },   // 1_Green_ShoppingBasket
            { "72d1b2bd954b6d1498b72ca70066b7f9", 0.3f },   // 3_Green_ShoppingBasket
            { "9567ed7efd1d49e4eb0a308567a76ee4", 0.3f },   // 2_Green_ShoppingBasket
        };

        private sealed class LooksThing
        {
            public string Id, Key, Name;
            public bool Wall, Door;
            public Vector3 At;
        }

        private readonly List<LooksThing> _looks = new List<LooksThing>();
        private Dictionary<string, ModWorldObject> _looksPlaced;
        private LogCapture _looksLog;
        private int _looksOrder;
        private bool _looksReady;


        private bool LooksAsked => Words.Contains(LooksWord);

        private static string LooksV(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:F2},{1:F2},{2:F2}", v.x, v.y, v.z);
        private static void LooksSay(string text) => Info("LOOKS " + text + " utc=" + DateTime.UtcNow.ToString("HHmmss.fff", CultureInfo.InvariantCulture));

        private GameObject LooksObject(LooksThing t) => _looksPlaced.TryGetValue(t.Id, out var o) && o.IsValid ? o.GameObject : null;

        private static bool LooksReal(GameObject go)
        {
            var b = go ? go.GetComponent<HawkNetworkBehaviour>() : null;
            return b != null && b.networkObject != null;
        }

        private static Bounds LooksBounds(GameObject go)
        {
            var all = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.bounds.size != Vector3.zero).ToList();
            var box = all.Count > 0 ? all[0].bounds : new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in all) box.Encapsulate(r.bounds);
            return box;
        }

        private IEnumerator LooksBeforeJoin()
        {
            if (!LooksAsked) yield break;
            _looksLog = new LogCapture(true);
            _catStop = null;
            if (!Words.Contains("rund") || !RunLocked("rund")) { Check("looks: the words have rund and the run's world is locked", false, _only.Value); yield break; }
            BuildMode.NoMenuAtStart = true;
            yield return Guard("looks: the start", RunaStart(false), 420f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("looks: a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            _looksPlaced = (Dictionary<string, ModWorldObject>)AccessTools.Field(typeof(Overlay), "Placed").GetValue(null);
            yield return Guard("looks: the things", LooksWorld(), 400f);
        }

        private void LooksRows(Vector3 field)
        {
            var shown = Catalogue.All.SelectMany(p => p.Items).Where(i => i.Shown).ToList();
            var walls = shown.Where(i => i.OldGroup == "House walls").OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
            var others = shown.Except(walls).OrderBy(i => i.Group, StringComparer.Ordinal).ThenBy(i => i.Name, StringComparer.Ordinal).ToList();
            var extra = new[] { walls.First(i => i.Name == "Brick Wall Corner"), walls.First(i => i.Name == "Yellow Outline Corner") };
            var all = walls.Concat(extra).Concat(others).ToList();
            _looks.Clear();
            var size = new Func<CatalogueItem, float>(i => Mathf.Max(3f, i.Size));
            float z = field.z + 8f, x = field.x - 36f, deepest = 0f;
            for (int n = 0; n < all.Count; n++)
            {
                var item = all[n];
                float wide = size(item);
                // The walls have their own rows, with room in front to walk at them.
                if (x + wide > field.x + 36f || n == 6 || n == walls.Count + extra.Length)
                {
                    z += Mathf.Max(8f, deepest + 2f);
                    x = field.x - 36f;
                    deepest = 0f;
                }
                var at = OnGround(new Vector3(x + wide / 2f, field.y, z));
                if (LooksLift.TryGetValue(item.Key, out float lift)) at.y += lift;
                bool wall = n < walls.Count;
                _looks.Add(new LooksThing { Id = "looks-" + n, Key = item.Key, Name = item.Name, At = at, Wall = wall, Door = wall && item.Name.Contains("Door") });
                x += wide + 3f;
                deepest = Mathf.Max(deepest, wide);
            }
        }

        private IEnumerator LooksWorld()
        {
            var ground = new Outcome();
            yield return RunaField(ground);
            Check("looks: the open ground", ground.Ok, LooksV(_field));
            if (!ground.Ok) yield break;
            LooksRows(_field);
            Check("looks: 74 things, 72 shown kinds", _looks.Count == 74 && _looks.Select(t => t.Key).Distinct().Count() == 72,
                $"{_looks.Count} things, {_looks.Select(t => t.Key).Distinct().Count()} kinds");
            var to = new StringBuilder();
            int walls = _looks.Count(t => t.Wall);
            for (int n = 0; n < _looks.Count; n++)
            {
                var t = _looks[n];
                if (to.Length > 0) to.Append(',');
                var line = RunaLine(t.Id, t.Key, t.Name, t.At);
                if (n == walls) line = line.Substring(0, line.Length - 1) + ",\"colour\":\"red\"}";
                if (n == walls + 1) line = line.Substring(0, line.Length - 1) + ",\"scale\":2}";
                to.Append(line);
            }
            Check("looks: the records are written", UseFile(WithRecords(CleanText(), to)), _looks.Count + " records");
            yield return Until(() => _looks.All(t => LooksObject(t) && !_looksPlaced[t.Id].IsHeld), 90f, new Outcome());
            yield return Wait(5f);
            foreach (var t in _looks)
            {
                var go = LooksObject(t);
                var box = go ? LooksBounds(go) : default;
                Info($"FAR expect g=looks id={t.Id} key={t.Key} pos={LooksV(go ? go.transform.position : t.At)} loose=0 shape=0");
                LooksSay($"thing id={t.Id} name={t.Name} made={(bool)go} real={LooksReal(go)} solid={(go ? go.GetComponentsInChildren<Collider>().Count(c => c.enabled && !c.isTrigger) : 0)}"
                    + $" box={LooksV(box.center)} size={LooksV(box.size)}");
            }
            var missing = _looks.Where(t => !LooksObject(t)).Select(t => t.Name).ToList();
            var copies = _looks.Where(t => LooksObject(t) && !LooksReal(LooksObject(t))).Select(t => t.Name).ToList();
            Check("looks: all 74 stand", missing.Count == 0, string.Join(", ", missing));
            Check("looks: each is the game's own object, none fell back to a copy", copies.Count == 0, string.Join(", ", copies));
            Check("looks: every house wall is solid", _looks.Where(t => t.Wall).All(t => LooksObject(t) && LooksObject(t).GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger)));
            yield return Shot("looks-host-rows");
            _looksReady = missing.Count < _looks.Count;
        }

        private IEnumerator LooksTell(string word, float wait = 1f)
        {
            if (RemotePlayer == null) { LooksSay("ORDER not sent (no guest) " + word); yield break; }
            var sent = ModNotify.Banner(this, RemotePlayer, "WS2 " + ++_looksOrder + " " + word + " 0");
            LooksSay($"order {_looksOrder} {word} sent {sent}");
            yield return Wait(wait);
        }

        private static PlayerController LooksPc() => RemotePlayer?.GameController as PlayerController;
        private static Vector3 LooksGuestAt() { var pc = LooksPc(); return pc && pc.GetPlayerCharacter() ? pc.GetPlayerTransform().position : Vector3.zero; }

        private IEnumerator LooksPut(Vector3 at)
        {
            var player = RemotePlayer;
            if (player == null) yield break;
            bool done = false;
            string said = "no answer";
            player.Teleport(this, at, null, r => { done = true; said = r.ToString(); });
            yield return Until(() => done, 20f, new Outcome());
            LooksSay($"teleport to={LooksV(at)} answer={said} guest={LooksV(LooksGuestAt())}");
            yield return Wait(2f);
        }

        private IEnumerator LooksGuestIn(float limit, Outcome o)
        {
            yield return Until(() => LooksGuestAt() != Vector3.zero, limit, o);
            if (o.Ok) yield return Wait(5f);
            LooksSay($"guest in={o.Ok} after={o.Seconds:F0}s at={LooksV(LooksGuestAt())}");
        }

        // Where the guest stands to be among all of them: everything is within the helper's 150 m.
        private Vector3 LooksViewpoint => OnGround(_field + new Vector3(0f, 0f, -4f)) + Vector3.up;

        private IEnumerator LooksCases()
        {
            if (!LooksAsked || !_looksReady) { if (LooksAsked) Check("looks: the things were made", false); yield break; }
            var o = new Outcome();
            yield return LooksGuestIn(120f, o);
            Check("looks: the guest is in with a character", o.Ok);
            if (!o.Ok) yield break;
            yield return Guard("looks: what the guest has", LooksSee("looks"), 300f);
            yield return Guard("looks: the guest walks at the walls", LooksWalk(), 300f);
            yield return Guard("looks: leaving and coming back", LooksAway(), 300f);
            yield return Guard("looks: breaking", LooksBreak(), 120f);
            yield return Guard("looks: picking up, undo, delete", LooksEdit(), 200f);
            yield return LooksTell("bye", 6f);
            RundErrors("looks", _looksLog);
            if (_runaArmed) CatUnchanged("s:looks");
            Check("looks: money, clothes, presents and statistics are as before", _catStop == null, _catStop ?? "");
        }

        private IEnumerator LooksSee(string why)
        {
            yield return LooksPut(LooksViewpoint);
            yield return LooksTell("list:" + why, 5f);
            // A picture of each row from its front.
            foreach (var row in _looks.GroupBy(t => Mathf.RoundToInt(t.At.z)).OrderBy(g => g.Key))
            {
                float z = row.First().At.z, mid = (row.Min(t => t.At.x) + row.Max(t => t.At.x)) / 2f;
                float wide = row.Max(t => t.At.x) - row.Min(t => t.At.x);
                var to = new Vector3(mid, _field.y + 2f, z);
                var from = to + new Vector3(0f, 7f, -Mathf.Max(14f, wide * 0.55f));
                LooksSay("row " + string.Join("; ", row.Select(t => t.Name).ToArray()));
                yield return LooksTell($"look:{LooksV(from)}>{LooksV(to)}", 3f);
            }
        }

        private IEnumerator LooksWalk()
        {
            foreach (var t in _looks.Where(x => x.Wall))
            {
                var go = LooksObject(t);
                if (!go) continue;
                var box = LooksBounds(go);
                // The way through is across the thin side: +z for a wall, +x for the wood frame that runs along z.
                var through = box.size.x >= box.size.z ? Vector3.forward : Vector3.right;
                // A corner is walked at its long side, a door in the middle of its wall, which is at the pivot's x.
                var mid = t.Door ? new Vector3(t.At.x, t.At.y, box.center.z) : new Vector3(box.center.x, t.At.y, t.Name.Contains("Corner") ? t.At.z : box.center.z);
                yield return LooksPut(mid - through * 2.5f + Vector3.up);
                var from = LooksGuestAt();
                yield return LooksTell($"walkyaw:{(through == Vector3.right ? 90 : 0)}", 2.5f);
                var to = LooksGuestAt();
                yield return LooksTell("calm", 1f);
                bool crossed = Vector3.Dot(to - mid, through) > 0.3f;
                LooksSay($"walk name={t.Name} from={LooksV(from)} to={LooksV(to)} crossed={crossed}");
                bool walked = Vector3.Dot(to - from, through) > 0.8f;
                if (t.Door) Check($"looks: the guest walks through the doorway of {t.Name}", walked && crossed, LooksV(to));
                else Check($"looks: {t.Name} stops the guest", walked && !crossed, LooksV(to));
            }
        }

        private IEnumerator LooksAway()
        {
            yield return LooksTell("leave:10", 30f);
            var o = new Outcome();
            yield return LooksGuestIn(120f, o);
            Check("looks: the guest comes back", o.Ok);
            yield return LooksPut(LooksViewpoint);
            yield return LooksTell("list:late", 5f);
            var back = new Outcome();
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Travel(_field.x + 200f, _field.z, () => Ground(_field.x + 200f, _field.z), back);
            yield return Wait(8f);
            yield return LooksTell("list:hostaway", 5f);
            yield return RunaField(back);
            yield return Wait(8f);
            yield return LooksTell("list:hostback", 5f);
            Check("looks: all still stand with the host back", _looks.All(t => LooksObject(t)), $"{_looks.Count(t => LooksObject(t))} of {_looks.Count}");
        }

        private static int LooksNetworked() => UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>().Count(b => b && b.networkObject != null);

        // The game's blast on every script that takes one.
        private static int LooksBlast(GameObject go)
        {
            int told = 0;
            foreach (var script in go.GetComponentsInChildren<MonoBehaviour>())
            {
                if (!script) continue;
                var method = script.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
                    .FirstOrDefault(m => m.Name == "Explode" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "ExplodeData");
                if (method == null) continue;
                var data = Activator.CreateInstance(method.GetParameters()[0].ParameterType);
                foreach (var (name, value) in new (string, object)[] { ("position", go.transform.position + Vector3.back), ("force", 500f), ("radius", 5f) })
                    data.GetType().GetField(name)?.SetValue(data, value);
                method.Invoke(script, new[] { data });
                told++;
            }
            return told;
        }

        private IEnumerator LooksBreak()
        {
            int networked = LooksNetworked();
            var where = _looks.ToDictionary(t => t.Id, t => LooksObject(t) ? LooksObject(t).transform.position : t.At);
            int blasts = 0;
            foreach (var t in _looks)
            {
                var go = LooksObject(t);
                if (go) blasts += LooksBlast(go);
            }
            LooksSay($"blasts on {blasts} scripts");
            yield return Wait(5f);
            // A heavy box at speed, for what a car or a falling thing does: at every wall, the snowman, the tree, the ore.
            var rams = new List<GameObject>();
            foreach (var t in _looks.Where(x => x.Wall || x.Name.Contains("Snowman") || x.Name.Contains("Tree") || x.Name.Contains("Wall")))
            {
                var go = LooksObject(t);
                if (!go) continue;
                var box = LooksBounds(go);
                var along = box.size.x >= box.size.z ? Vector3.forward : Vector3.right;
                var ram = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ram.transform.position = new Vector3(box.center.x, t.At.y + 1f, box.center.z) - along * (Mathf.Min(box.size.x, box.size.z) / 2f + 1.5f);
                var body = ram.AddComponent<Rigidbody>();
                body.mass = 500f;
                body.useGravity = false;
                body.velocity = along * 15f;
                rams.Add(ram);
            }
            yield return Wait(3f);
            foreach (var r in rams) UnityEngine.Object.Destroy(r);
            yield return Wait(5f);
            var gone = _looks.Where(t => !LooksObject(t)).Select(t => t.Name).ToList();
            var moved = _looks.Where(t => LooksObject(t) && Vector3.Distance(LooksObject(t).transform.position, where[t.Id]) > 0.05f).Select(t => t.Name).ToList();
            Check("looks: after blasts and blows everything is there", gone.Count == 0, string.Join(", ", gone));
            Check("looks: and nothing has moved", moved.Count == 0, string.Join(", ", moved));
            int now = LooksNetworked();
            Check("looks: no new thing of the game (ore, log, basket, broken parts)", now <= networked, $"{networked} before, {now} after");
            foreach (var t in _looks.Where(x => x.Wall))
            {
                var go = LooksObject(t);
                if (!go) continue;
                foreach (var script in go.GetComponentsInChildren<MonoBehaviour>())
                {
                    var type = script ? script.GetType() : null;
                    if (type?.Name == "ConstructionPiece")
                        LooksSay($"piece {t.Name} resources={AccessTools.Field(type, "bHasResources")?.GetValue(script)} hits={AccessTools.Field(type, "currentHit")?.GetValue(script)}");
                    if (type?.Name == "ConstructionDestructable")
                        LooksSay($"destructable {t.Name} destructed={AccessTools.Field(type, "bDestructed")?.GetValue(script)}");
                }
            }
            yield return Shot("looks-host-after");
            yield return LooksTell("list:broken", 5f);
        }

        // Build Mode's map editing on the walls: up into the hand (today's copy, so its box is what 0.3.0 showed) and back.
        private IEnumerator LooksEdit()
        {
            var me = Player(0);
            foreach (var t in _looks.Where(x => x.Wall))
            {
                if (!LooksObject(t)) continue;
                var o = _looksPlaced[t.Id];
                var real = LooksBounds(o.GameObject);
                var at = o.GameObject.transform.position;
                var turn = o.GameObject.transform.rotation;
                bool held = o.Hold();
                yield return Wait(0.5f);
                var copy = held ? LooksBounds(o.GameObject) : default;
                var result = ModRespawnResult.Blocked;
                if (held) Overlay.Move(o, at, turn, r => result = r, null, me);
                yield return Wait(1f);
                var after = o.IsValid ? LooksBounds(o.GameObject) : default;
                float off = held ? Vector3.Distance(copy.center, real.center) + Vector3.Distance(copy.size, real.size) : -1f;
                LooksSay($"edit {t.Name} held={held} put={result} copyBox={LooksV(copy.center)}/{LooksV(copy.size)} realBox={LooksV(real.center)}/{LooksV(real.size)}");
                Check($"looks: {t.Name} is picked up and put back as the game's own", held && result == ModRespawnResult.Done && LooksReal(LooksObject(t))
                    && Vector3.Distance(after.center, real.center) < 0.05f, $"held {held}, {result}");
                Check($"looks: {t.Name} looks for the host as its copy did", off >= 0f && off < 0.1f, $"{off:F2}");
            }
            var wall = _looks.First(x => x.Wall && !x.Door);
            if (!LooksObject(wall)) yield break;
            var one = _looksPlaced[wall.Id];
            var from = one.GameObject.transform.position;
            if (one.Hold()) Overlay.Move(one, from + Vector3.back * 2f, one.GameObject.transform.rotation, r => { }, null, me);
            yield return Wait(3f);
            yield return LooksTell("list:moved", 4f);
            string said = Overlay.Undo(me);
            yield return Wait(3f);
            Check("looks: a moved wall goes back with undo", LooksObject(wall) && Vector3.Distance(LooksObject(wall).transform.position, from) < 0.1f, said);
            using (Overlay.Step(me, "Thing deleted")) Check("looks: a wall is deleted", LooksObject(wall) && Overlay.Delete(_looksPlaced[wall.Id]));
            yield return Wait(3f);
            yield return LooksTell("list:deleted", 5f);
            said = Overlay.Undo(me);
            yield return Wait(5f);
            Check("looks: and undo brings it back as the game's own", LooksReal(LooksObject(wall)), said);
            yield return LooksTell("list:undone", 5f);
        }
    }
}
