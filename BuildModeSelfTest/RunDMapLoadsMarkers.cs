// s:maploads part one, the markers. Drives through column and ring, how many columns, the column's
// square unloading, and a hidden column with a death, a takeover of a split-screen place and a rejoin.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string MlColumnPrefab = "5a05feef14c5ac9488c0eacbb3c1c8fa";
        private readonly List<HawkNetworkBehaviour> _mlColumns = new List<HawkNetworkBehaviour>();
        private Bounds _mlColumnBox;
        private int _mlAsked;

        private IEnumerator MlMarkers(bool squaresOnly)
        {
            var o = new Outcome();
            var u = Flat2D(GlRoadFar - GlRoad).normalized;
            var loaders = new List<GameObject>();
            try
            {
                foreach (float d in new[] { 0f, 70f, 140f, 210f })
                {
                    var l = new GameObject("ST maploads loader");
                    l.transform.position = new Vector3((GlRoad + u * d).x, 0f, (GlRoad + u * d).z);
                    l.AddComponent<WorldKeepChunkLoadedLock>();
                    loaders.Add(l);
                }
                var beside = GlRoad + u * 60f + Vector3.Cross(Vector3.up, u) * 14f;
                yield return Travel(beside.x, beside.z, () => Ground(beside.x, beside.z), o);
                Check("maploads: the road is reached", o.Ok, o.Detail);
                if (!o.Ok) yield break;
                yield return Wait(8f);
                if (!squaresOnly)
                {
                    yield return Guard("maploads drives", MlDrives(u), 450f);
                    yield return Guard("maploads hidden", MlHidden(u), 420f);
                }
                // The search for a free site can take 3 minutes by itself.
                yield return Guard("maploads squares", MlSquares(u), 500f);
                if (!squaresOnly) yield return Guard("maploads counts", MlCounts(), 350f);
            }
            finally
            {
                foreach (var l in loaders) Object.Destroy(l);
                foreach (var c in _mlColumns)
                    if (c != null && c.networkObject != null) c.networkObject.Destroy();
                _mlColumns.Clear();
            }
        }

        // The friend at the wheel, the game's traffic off. Judged as s:gamelooks G16, from the host's steps.
        private IEnumerator MlDrives(Vector3 u)
        {
            var marker = OnGround(GlRoad + u * 60f);
            var side = Vector3.Cross(Vector3.up, u);
            var traffic = Object.FindObjectOfType<TrafficManager>();
            MlCheck("drives: the traffic is off", traffic != null ? null : "no traffic manager");
            if (traffic != null) traffic.SetTrafficEnabled(false);
            try
            {
                var passes = new Dictionary<string, List<GameLooksRules.Pass>>();
                foreach (var kind in new[] { "empty", "column", "ring" })
                {
                    var records = new StringBuilder();
                    if (kind == "empty") GlRecord(records, "ml-road-none", Shapes.MarkerBox, OnGround(marker + side * 30f), null);
                    else GlRecord(records, "ml-road", Shapes.MarkerBox, marker, kind == "column" ? "green" : "ring", new Vector3(4f, 3f, 4f));
                    var ready = new Outcome();
                    yield return RundPlant("maploads drives, " + kind, records, ready);
                    if (!ready.Ok) yield break;
                    if (kind != "empty") yield return GlStand($"maploads drives: the {kind} stands on the road", new[] { ("ml-road", kind == "column" ? "green" : "ring") }, 20f);
                    var got = passes[kind] = new List<GameLooksRules.Pass>();
                    for (int i = 1; i <= 5 && got.Count(x => x.Reached) < GameLooksRules.Passes; i++)
                        yield return MlDrive(kind + i, marker, u, got);
                }
                MlCheck("drives: through the column, no slowing and no push", GameLooksRules.Drive(passes["empty"], passes["column"]));
                MlCheck("drives: through the race ring, no slowing and no push", GameLooksRules.Drive(passes["empty"], passes["ring"]));
            }
            finally
            {
                if (traffic != null) traffic.SetTrafficEnabled(true);
                UseFile(RundEmpty());
            }
        }

        private IEnumerator MlDrive(string label, Vector3 marker, Vector3 u, List<GameLooksRules.Pass> into)
        {
            var got = new List<GameObject>();
            var start = OnGround(marker + u * 120f);
            yield return MkGuestAt(OnGround(start + Vector3.Cross(Vector3.up, u) * 5f), marker, 1f);
            yield return RaceCar("maploads drive " + label, start + Vector3.up * 0.4f, Quaternion.LookRotation(-u), got);
            if (got[0] == null) yield break;
            yield return Wait(1.5f);
            var car = got[0];
            var vehicle = car.GetComponent<PlayerVehicle>();
            vehicle.GetActionEnterExitInteract().RequestEnter(FarPc());
            var sat = new Outcome();
            yield return Until(() => vehicle.GetDriverPlayerController() == FarPc(), 8f, sat);
            Check($"maploads drive {label}: the friend is at the wheel", sat.Ok);
            if (sat.Ok)
            {
                yield return Wait(2f);
                var body = car.GetComponent<Rigidbody>();
                yield return JointTell($"speed:{label}:16", 0f);
                yield return JointTell("gas", 0f);
                var steps = new List<GameLooksRules.Step>();
                float t0 = Time.time, moving = 0f;
                while (car != null && Time.time - t0 < 14f)
                {
                    float along = Vector3.Dot(car.transform.position - marker, u), speed = Flat2D(body.velocity).magnitude;
                    if (moving == 0f && speed > 5f) moving = Time.time;
                    if (moving > 0f) steps.Add(new GameLooksRules.Step { Along = along, Speed = speed, Yaw = car.transform.eulerAngles.y });
                    if (along <= -15f || moving > 0f && Time.time - moving > 2f && speed < 3f) break;
                    yield return new WaitForFixedUpdate();
                }
                var pass = GameLooksRules.Judge(steps);
                into.Add(pass);
                MlSay($"drive {label}: {pass}; steps={steps.Count} ended={(steps.Count == 0 ? 0f : steps[steps.Count - 1].Along):F1}");
                if (!pass.Reached)
                {
                    yield return Shot("rund-ml-stopped-" + label);
                    yield return JointTell("shot:stopped-" + label, 3f);
                }
                if (car != null) body.velocity = Vector3.zero;
                yield return JointTell("calm", 1f);
                if (car != null) vehicle.GetActionEnterExitInteract().EvacuatePlayer(FarPc(), false);
                yield return Wait(1f);
            }
            RundDestroyQuiet("race");
            yield return Wait(1f);
        }

        private ModPlayer MlFriend(uint first, bool other) =>
            Net.Players.FirstOrDefault(p => !p.IsLocal && (p.NetworkId != first) == other);

        private void MlShow(ModPlayer who, string look)
        {
            string key = who == null ? ScriptedLooks.All : who.NetworkId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var why = Overlay.ScriptShow("ml-hide", "selftest", key, who, look);
            MlSay($"show {look} who={(who == null ? "all" : who.NetworkId.ToString())} why={why}");
            if (why != null) MlCheck("hidden: the look is taken", why);
            if (who == null)
            {
                var want = look == "hidden" ? ModRaceMarkerLook.Hidden : ModRaceMarkerLook.Green;
                MlCheck("hidden: everybody's look is " + want, SharedLook.WantedOf("ml-hide") == want ? null : SharedLook.WantedOf("ml-hide").ToString());
            }
        }

        // What the friend's PC shows, per local player: the judge reads these.
        private IEnumerator MlNodes(string label, params (string Who, ModPlayer P, bool Visible)[] expect)
        {
            yield return Wait(3f);
            foreach (var e in expect)
                MlSay($"nodesexpect {label} who={e.Who} player={(e.P?.GameController as PlayerController)?.networkObject?.GetNetworkID()} visible={e.Visible}");
            yield return JointTell("nodes:" + label, 3f);
        }

        private IEnumerator MlSecond(uint first, Outcome o)
        {
            yield return JointTell("guest", 0f);
            yield return Until(() => Net.Players.Count(p => !p.IsLocal && p.Position != null) == 2, 60f, o);
            MlCheck("hidden: the friend has two players", o.Ok ? null : "one");
            yield return Wait(6f);
        }

        private IEnumerator MlOne(Outcome o)
        {
            yield return JointTell("unguest", 0f);
            yield return Until(() => Net.Players.Count(p => !p.IsLocal) == 1, 70f, o);
            MlCheck("hidden: the friend's second player is gone", o.Ok ? null : "still two");
            yield return Wait(3f);
        }

        private IEnumerator MlHidden(Vector3 u)
        {
            var at = OnGround(GlRoad + u * 90f);
            var records = new StringBuilder();
            GlRecord(records, "ml-hide", Shapes.MarkerBox, at, "green", new Vector3(4f, 3f, 4f));
            var ready = new Outcome();
            yield return RundPlant("maploads hidden", records, ready);
            if (!ready.Ok) yield break;
            yield return GlStand("maploads hidden: the column stands", new[] { ("ml-hide", "green") }, 20f);
            var view = OnGround(at - u * 25f);
            yield return MkGuestAt(view, at, 3f);
            uint first = RemotePlayer.NetworkId;
            var o = new Outcome();
            yield return MlSecond(first, o);
            if (!o.Ok) yield break;
            var one = MlFriend(first, false);
            var two = MlFriend(first, true);
            yield return MlNodes("both-shown", ("one", one, true), ("two", two, true));

            // Hidden while dead: the player is nowhere until the respawn.
            var body = (two.GameController as PlayerController)?.GetPlayerCharacter();
            if (body) body.Kill(8f);
            yield return Wait(1.5f);
            MlCheck("hidden: player two is dead when the column is hidden", two.IsDead == true || two.Position == null ? null : "alive");
            MlShow(two, "hidden");
            yield return Until(() => two.IsDead != true && two.Position != null, 40f, o);
            MlCheck("hidden: player two is back", o.Ok ? null : "still dead");
            yield return Wait(3f);
            yield return MlNodes("after-death", ("one", one, true), ("two", two, false));

            // One player's "hidden" stays with that player; the other takes no harm.
            MlShow(two, null);
            yield return MlNodes("shown-again", ("one", one, true), ("two", two, true));

            // The place of player two is taken over while the column is hidden for all.
            yield return MlOne(o);
            if (!o.Ok) yield break;
            MlShow(null, "hidden");
            yield return MlNodes("hidden-all", ("one", MlFriend(first, false), false));
            yield return MlSecond(first, o);
            if (!o.Ok) yield break;
            yield return MlNodes("taken-over", ("one", MlFriend(first, false), false), ("two", MlFriend(first, true), false));
            MlShow(null, null);
            yield return MlNodes("taken-over-shown", ("two", MlFriend(first, true), true));

            // Hidden for player one, then the other leaves and joins: sees it; player one still doesn't.
            one = MlFriend(first, false);
            MlShow(one, "hidden");
            yield return MlOne(o);
            if (!o.Ok) yield break;
            yield return MlSecond(first, o);
            if (!o.Ok) yield break;
            yield return MlNodes("one-hidden", ("one", MlFriend(first, false), false), ("two", MlFriend(first, true), true));
            yield return MlOne(o);

            // A friend joins while it is hidden for all.
            MlShow(MlFriend(first, false), null);
            MlShow(null, "hidden");
            yield return JointTell("leave:10", 0f);
            yield return Until(() => !FarGuest(), 40f, o);
            MlCheck("hidden: the friend left", o.Ok ? null : "he is still here");
            var back = new Outcome();
            yield return FarGuestIn(180f, back);
            MlCheck("hidden: the friend is back", back.Ok ? null : "no character");
            if (!back.Ok) yield break;
            yield return JointTell("quiet");   // he takes pictures again after a join; the counts follow
            yield return MkGuestAt(view, at, 5f);
            yield return MlNodes("rejoined", ("one", RemotePlayer, false));
            MlShow(null, null);
            yield return MlNodes("rejoined-shown", ("one", RemotePlayer, true));
            UseFile(RundEmpty());
            yield return Wait(3f);
        }

        private void MlSquare(string when, Vector3 at)
        {
            var squares = new HashSet<Vector2Int>();
            ModWorld.LoadedSquares(squares);
            bool loaded = squares.Contains(WorldManager.WorldToChunkSpace(at));
            MlSay($"square {when} loaded={loaded} areaAt={SquareWatch.AreaAt(at) ?? "null"} squares={squares.Count} columns={ModRaceMarkers.Count}");
        }

        // The friend away first, then the host, so that nobody holds the square.
        private IEnumerator MlSquares(Vector3 u)
        {
            var at = OnGround(GlRoad + u * 90f);
            var records = new StringBuilder();
            GlRecord(records, "ml-square", Shapes.MarkerBox, at, "green", new Vector3(4f, 3f, 4f));
            var ready = new Outcome();
            yield return RundPlant("maploads squares", records, ready);
            if (!ready.Ok) yield break;
            yield return GlStand("maploads squares: the column stands", new[] { ("ml-square", "green") }, 20f);
            MlSquare("before", at);
            var o = new Outcome();
            var loaders = Object.FindObjectsOfType<WorldKeepChunkLoadedLock>().Where(l => l.name == "ST maploads loader").ToList();
            foreach (var l in loaders) l.gameObject.SetActive(false);
            try
            {
                var free = new Outcome();
                yield return MlFreeSite("S", _ => { }, free);
                MlCheck("squares: a free site far from the road", free.Ok ? null : "not measured: none is free");
                if (!free.Ok) yield break;
                var there = LocalPc().GetPlayerTransform().position;
                yield return MkGuestAt(there + new Vector3(3f, 0f, 0f), there, 10f);
                MlCheck("squares: both are over 1000 m away",
                    Flat2D(there - at).magnitude > 1000f && Flat2D(FarGuestAt() - at).magnitude > 1000f ? null : $"{FarV(there)} {FarV(FarGuestAt())}");
                yield return Wait(40f);
                MlSquare("during", at);
                yield return Travel(at.x + 14f, at.z, () => Ground(at.x + 14f, at.z), o);
                yield return MkGuestAt(OnGround(at - u * 25f), at, 8f);
                MlSquare("after", at);
                yield return JointTell("nodes:square-after", 3f);
                yield return JointTell("shot:square-after", 3f);
            }
            finally
            {
                foreach (var l in loaders) if (l) l.gameObject.SetActive(true);
                UseFile(RundEmpty());
            }
            yield return Wait(3f);
        }

        // Raw columns: the product stops at 32 and this measures up to 50.
        private IEnumerator MlColumns(int count, int look)
        {
            var spawn = ModInterop.Method(typeof(NetworkPrefab), "SpawnNetworkPrefab",
                typeof(string), typeof(Action<HawkNetworkBehaviour>), typeof(Vector3?), typeof(Quaternion?));
            var across = new[] { -0.5f, 0.5f, -1.5f, 1.5f, -2.5f, 2.5f, -3.5f, 3.5f, -4.5f, 4.5f };
            while (_mlAsked < count)
            {
                int i = _mlAsked++;
                float d = new[] { 60f, 95f, 130f, 165f, 200f }[i % 5];
                var at = _field + new Vector3(across[i / 5] * d / 8f, 0f, -100f + d);
                var root = (Ground(at.x, at.z) ?? at) - new Vector3(_mlColumnBox.center.x, _mlColumnBox.min.y, _mlColumnBox.center.z);
                ModInterop.Call(spawn, null, MlColumnPrefab, (Action<HawkNetworkBehaviour>)(nb =>
                {
                    if (nb == null) return;
                    _mlColumns.Add(nb);
                    foreach (var c in nb.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    MlLook(nb, look);
                }), (Vector3?)root, (Quaternion?)Quaternion.identity, null, false, true);
                yield return null;
            }
            var o = new Outcome();
            yield return Until(() => _mlColumns.Count == count, 30f, o);
            MlCheck($"counts: {count} columns are there", MapLoadsRules.AllThere(_mlColumns.Count, count));
        }

        // The message a race sends its own racers; -1 hides.
        private static void MlLook(HawkNetworkBehaviour nb, int look)
        {
            var mission = nb.GetComponent<RaceJobMission>();
            var pc = FarPc();
            if (!mission || !pc) { MlSay("look not sent"); return; }
            // A field on Steam, a property on Game Pass.
            byte rpc = (byte)ScriptMember(mission, "RPC_CLIENT_UPDATE_NODE");
            mission.networkObject.SendRPC(rpc, pc.networkObject.GetOwner(), (short)(look == 0 ? 0 : -1), (short)-1, (short)-1, (short)-1,
                pc.networkObject.GetNetworkID(), true);
        }

        private IEnumerator MlColumnsGone()
        {
            foreach (var c in _mlColumns)
                if (c != null && c.networkObject != null) c.networkObject.Destroy();
            _mlColumns.Clear();
            _mlAsked = 0;
            yield return Wait(3f);
        }

        private IEnumerator MlMeasure(string label)
        {
            yield return Wait(5f);
            yield return JointTell("face:0", 1f);
            yield return JointTell("shot:count-" + label, 3f);
            MlSay($"count {label} columns={_mlColumns.Count}");
            yield return JointTell($"frames:{label}:10", 13f);
        }

        private IEnumerator MlCounts()
        {
            yield return JointTell("quiet");
            var load = Addressables.LoadAssetAsync<GameObject>(MlColumnPrefab);
            var o = new Outcome();
            yield return Until(() => load.IsDone, 30f, o);
            var prefab = o.Ok ? load.Result : null;
            var node = prefab ? prefab.GetComponentInChildren<RaceJobMarkerNode>(true) : null;
            var renderers = node ? node.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            MlCheck("counts: the column's prefab", renderers.Length > 0 ? null : "no renderer");
            if (renderers.Length == 0) yield break;
            _mlColumnBox = new Bounds();
            var toRoot = Matrix4x4.TRS(prefab.transform.position, prefab.transform.rotation, Vector3.one).inverse;
            bool any = false;
            foreach (var r in renderers)
            {
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                var m = toRoot * r.transform.localToWorldMatrix;
                foreach (float x in new[] { -1f, 1f })
                    foreach (float y in new[] { -1f, 1f })
                        foreach (float z in new[] { -1f, 1f })
                        {
                            var p = m.MultiplyPoint3x4(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, new Vector3(x, y, z)));
                            if (!any) { _mlColumnBox = new Bounds(p, Vector3.zero); any = true; }
                            else _mlColumnBox.Encapsulate(p);
                        }
            }
            var there = new Outcome();
            yield return Travel(_field.x, _field.z, () => Ground(_field.x, _field.z), there);
            yield return StandUp(LocalPc(), OnGround(_field + new Vector3(40f, 0f, -110f)), _field);
            var at = OnGround(_field + new Vector3(0f, 0f, -100f));
            yield return MkGuestAt(at, at + Vector3.forward * 100f, 6f);
            yield return JointTell("vsync:off", 2f);
            // "none" between the counts too, so a drift shows.
            yield return MlMeasure("none1");
            yield return MlColumns(20, 0);
            yield return MlMeasure("n20");
            foreach (var c in _mlColumns) MlLook(c, -1);
            yield return JointTell("nodes:hidden20", 1f);
            yield return MlMeasure("hidden20");
            yield return MlColumnsGone();
            yield return MlMeasure("none2");
            yield return MlColumns(32, 0);
            yield return MlMeasure("n32");
            yield return MlColumns(50, 0);
            yield return JointTell("nodes:n50", 1f);
            yield return MlMeasure("n50");
            yield return MlColumnsGone();
            yield return MlMeasure("none3");
            yield return JointTell("vsync:on", 2f);
        }
    }
}
