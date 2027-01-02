// s:maploads (test only, never released): a measuring run of loading maps.
// Two PCs, the friend without mods. First part: the markers (RunDMapLoadsMarkers.cs). Second part: the big pieces, then 100, 200 and 500 things.
// The friend's side is judged from both logs.
// Words: "rund mods:build s:maploads"; s:maploads-markers or s:maploads-loads run one part alone. s:maploads-rest runs only what an earlier run didn't measure.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BuildModeMod;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string MlTower = "8da81801d133756469a55e8bf3feed2c", MlGarage = "c47903b2aa7096d438b0606822118cad",
            MlFence = "9b7c58e99dd111a4d8e6eccbfee11934";

        private bool MapLoadsAsked => MapLoadsRules.Markers(Words) || MapLoadsRules.Loads(Words) || MapLoadsRules.RunsRest(Words);

        private int _mlFails, _mlSerial;
        private Vector3 _mlC, _mlFar, _mlSite;   // _mlSite: the free far site found, tried first after that

        // One line per thing as it happens, so a crash keeps what was measured.
        private static void MlSay(string text) => Info("ML " + text + " utc=" + FarUtc);

        private void MlCheck(string what, string wrong)
        {
            if (wrong != null) _mlFails++;
            Check("maploads " + what, wrong == null, wrong ?? "");
            MlSay($"check {(wrong == null ? "pass" : "fail")} {what}: {wrong}");
        }

        private IEnumerator MlBeforeJoin()
        {
            _farLog = new LogCapture(true);
            _catStop = null;
            if (!Words.Contains("rund") || !RunLocked("rund")) { Check("maploads: the words have rund and the run's world is locked", false, _only.Value); yield break; }
            BuildMode.NoMenuAtStart = true;
            yield return Guard("maploads: the start", RunaStart(false), 420f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("maploads: a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            var open = new Outcome();
            yield return RundOpenGround("maploads", open);   // sets _field, where the columns are counted
            if (!open.Ok) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return Wait(1f);
            _farPlaced = (Dictionary<string, ModWorldObject>)AccessTools.Field(typeof(Overlay), "Placed").GetValue(null);
            _farComing = (HashSet<string>)AccessTools.Field(typeof(Overlay), "Coming").GetValue(null);
            _far.Clear();
            if (!_farTracking) { _farTracking = true; StartCoroutine(FarTrack()); }   // RunDFar.cs: made, removed, worst frame
            _farReady = true;
        }

        private IEnumerator MlCases()
        {
            if (!_farReady) { Check("maploads: the world was made", false); yield break; }
            var o = new Outcome();
            yield return FarGuestIn(180f, o);
            Check("maploads: the guest is in with a character", o.Ok);
            if (!o.Ok) yield break;
            Object.FindObjectOfType<WorldManager>().SetViewDistance(4f);
            SetWeather(FindWeathers("maploads").Clear);
            yield return SetHour(LampDay);
            yield return JointTell("quiet");

            if (MapLoadsRules.Markers(Words))
            {
                _mlFails = 0;
                MlSay("part markers start");
                yield return Guard("maploads markers", MlMarkers(false), 1500f);
                MlSay($"part markers end fails={_mlFails}");
            }
            if (MapLoadsRules.Loads(Words))
            {
                _mlFails = 0;
                // Nothing of the first part may be left when this one starts.
                yield return Guard("maploads: empty stage", MlEmpty(), 300f);
                var wrong = MapLoadsRules.Between(MlOurs(), ModRaceMarkers.Count, MlFriendPlayers());
                if (wrong != null) { MlSay("part loads NOT RUN: " + wrong); Check("maploads loads: run", false, "not run: " + wrong); }
                else
                {
                    MlSay("part loads start");
                    yield return Guard("maploads loads", MlLoads(false), 2000f);
                    MlSay($"part loads end fails={_mlFails}");
                }
            }
            if (MapLoadsRules.RunsRest(Words))
            {
                _mlFails = 0;
                MlSay("part rest start");
                yield return Guard("maploads rest: squares", MlMarkers(true), 700f);
                yield return Guard("maploads: empty stage", MlEmpty(), 300f);
                var left = MapLoadsRules.Between(MlOurs(), ModRaceMarkers.Count, MlFriendPlayers());
                if (left == null) yield return Guard("maploads rest: loads", MlLoads(true), 1500f);
                else MlCheck("rest: the stage is empty for the loads", left);
                MlSay($"part rest end fails={_mlFails}");
            }
            yield return FarTell("bye", 6f);
            RundErrors("maploads", _farLog);
            if (_runaArmed) CatUnchanged(MapLoadsRules.Word);
        }

        private int MlOurs() => _farPlaced.Count(p => p.Value.IsValid);

        private static int MlFriendPlayers() => FarGuest() ? Net.Players.Count(p => !p.IsLocal) : 0;

        // Whatever the first part left behind when it stopped early: held keys, the friend away or with two players, vsync off.
        private IEnumerator MlEmpty()
        {
            yield return JointTell("calm", 1f);
            var o = new Outcome();
            yield return Until(() => FarGuest(), 180f, o);
            if (Net.Players.Count(p => !p.IsLocal) > 1)
            {
                yield return JointTell("unguest", 0f);
                yield return Until(() => Net.Players.Count(p => !p.IsLocal) == 1, 70f, o);
            }
            yield return JointTell("vsync:on", 1f);
            yield return JointTell("quiet");
            UseFile(RundEmpty());
            _far.Clear();
            yield return Until(() => MlOurs() == 0 && ModRaceMarkers.Count == 0, 25f, o);
            yield return Wait(3f);
        }

        private IEnumerator MkGuestAt(Vector3 feet, Vector3 towards, float settle)
        {
            var player = RemotePlayer;
            if (player == null) yield break;
            var way = towards - feet;
            way.y = 0f;
            bool done = false;
            player.Teleport(this, feet + Vector3.up * 0.1f, way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : (Quaternion?)null, r => done = true);
            yield return Until(() => done, 30f, new Outcome());
            yield return Wait(settle);
        }

        // ------------------------------------------------------------------ records

        private sealed class MlRecord
        {
            public string Id, Key;
            public Vector3 At;
            public Quaternion Rot = Quaternion.identity;
        }

        // Every load gets new ids, as a loaded map does. The records are also what FarTrack follows.
        private void MlWrite(IEnumerable<MlRecord> records)
        {
            var to = new StringBuilder();
            _far.Clear();
            foreach (var r in records)
            {
                if (to.Length > 0) to.Append(',');
                to.Append("{\"id\":\"").Append(r.Id).Append("\",\"kind\":\"prop\",\"key\":\"").Append(r.Key).Append("\",\"name\":\"")
                    .Append(Catalogue.Find(r.Key)?.Name ?? r.Key).Append("\",\"pos\":[").Append(Numbers(r.At.x, r.At.y, r.At.z))
                    .Append("],\"rot\":[").Append(Numbers(r.Rot.x, r.Rot.y, r.Rot.z, r.Rot.w)).Append("],\"physics\":false}");
                _far.Add(new FarThing { Id = r.Id, Key = r.Key, Group = "ml", At = r.At });
            }
            Check("maploads: the records are written", UseFile(WithRecords(RundEmpty(), to)), _far.Count + " records");
        }

        private MlRecord MlNew(string key, Vector3 at, Quaternion? rot = null) =>
            new MlRecord { Id = $"m{++_mlSerial}~ml", Key = key, At = at, Rot = rot ?? Quaternion.identity };

        // The corner of a 40 x 40 m field round _mlC: two lying towers, a garage with its back to it, two fences.
        private List<MlRecord> MlPieces()
        {
            Vector3 On(float x, float z, float up) => OnGround(_mlC + new Vector3(x, 0f, z)) + Vector3.up * up;
            return new List<MlRecord>
            {
                MlNew(MlTower, On(-20f, -20f, 1.8f), Quaternion.Euler(0f, 0f, -90f)),     // south edge, towards +x
                MlNew(MlTower, On(-20f, -17.7f, 1.8f), Quaternion.Euler(0f, -90f, -90f)), // west edge, towards +z
                MlNew(MlGarage, On(0f, 26.3f, 0f), Quaternion.Euler(0f, 180f, 0f)),       // north, doors to +z
                MlNew(MlFence, On(20f, -3.19f, 0f), Quaternion.Euler(0f, 90f, 0f)),       // east
                MlNew(MlFence, On(20f, 3.19f, 0f), Quaternion.Euler(0f, 90f, 0f)),
            };
        }

        // Half Hard Hat Fences and foam blocks, half chairs, 3.5 m apart round `centre`.
        private List<MlRecord> MlMany(Vector3[] spots, int count)
        {
            var list = new List<MlRecord>();
            for (int i = 0; i < count; i++)
                list.Add(MlNew(i % 2 == 1 ? FarKinds[i / 2 % FarKinds.Length] : i % 4 == 0 ? MlFence : Overlay.FoamBlock, spots[i]));
            return list;
        }

        // MapLoadsRules.Spots round `centre`, on the ground.
        private Vector3[] MlSpots(Vector3 centre, bool far = false, bool clear = false)
        {
            var keep = far ? new[] { (0f, 0f) } : new[] { (-6f, -8f), (8f, -8f) };
            return MapLoadsRules.Spots(far, clear, keep).Take(MapLoadsRules.AroundHost)
                .Select(v => OnGround(centre + new Vector3(v.X, 0f, v.Z))).ToArray();
        }

        private static string MlQ(Quaternion q) => FarN4(q.x) + "," + FarN4(q.y) + "," + FarN4(q.z) + "," + FarN4(q.w);
        private static string FarN4(float v) => v.ToString("F4", CultureInfo.InvariantCulture);

        // What the friend's list with the same label has to show.
        private void MlExpect(string label, IEnumerable<MlRecord> records)
        {
            foreach (var r in records)
            {
                var name = !_farPlaced.TryGetValue(r.Id, out var o) || !o.IsValid ? "(not there)" : MlStands(r.Id) ? o.GameObject.name : "(not_solid)";
                MlSay($"expect {label} name={name.Replace(' ', '_')} pos={FarV(r.At)} rot={MlQ(r.Rot)}");
            }
        }

        private IEnumerator MlList(string label, Vector3 centre)
        {
            yield return JointTell($"pose:{label}:{FarN(centre.x)}:{FarN(centre.z)}:110", 3f);
        }

        // ------------------------------------------------------------------ part two

        private static Vector3 MlAt((float X, float Z) site) => new Vector3(site.X, 30f, site.Z);

        // The first of the sites that is dry, level and empty over everything the far things cover; the host ends up there.
        private IEnumerator MlFreeSite(string name, Action<Vector3> found, Outcome o)
        {
            var sites = MapLoadsRules.FarSites.Select(s => new Vector2(s.X, s.Z)).ToList();
            if (_mlSite != Vector3.zero) sites.Insert(0, new Vector2(_mlSite.x, _mlSite.z));
            float reach = MapLoadsRules.FarReach;
            yield return FarFreeSite(name, new Vector3(sites[0].x, 30f, sites[0].y), new[] { -reach, reach, -reach, reach },
                sites.Skip(1).ToArray(), v => { _mlSite = v; found(v); }, o);
            MlSay(o.Ok ? $"far site {name} at={FarV(_mlSite)}" : $"far site {name} none of {sites.Count} is free");
        }

        private IEnumerator MlLoads(bool rest)
        {
            // The game's traffic off for the whole part: it counts among the friend's things and stands in the way.
            var traffic = Object.FindObjectOfType<TrafficManager>();
            MlCheck("loads: the traffic is off", traffic != null ? null : "no traffic manager");
            if (traffic != null) traffic.SetTrafficEnabled(false);
            try { yield return MlLoadRows(rest); }
            finally { if (traffic != null) traffic.SetTrafficEnabled(true); }
        }

        private IEnumerator MlLoadRows(bool rest)
        {
            var o = new Outcome();
            var far = new Outcome();
            _mlFar = Vector3.zero;
            yield return MlFreeSite("M", v => _mlFar = v, far);
            MlCheck("row 7: a free far site", far.Ok ? null : "not run: none of the sites is free");
            var farSpots = far.Ok ? MlSpots(_mlFar, true) : null;
            yield return Travel(625f, -1172f, () => Ground(625f, -1172f), o);
            Check("maploads: the field is reached", o.Ok);
            if (!o.Ok) yield break;
            yield return Wait(5f);
            _mlC = OnGround(new Vector3(625f, 30f, -1172f));
            var spots = MlSpots(_mlC);
            var view = OnGround(_mlC + new Vector3(8f, 0f, -8f));
            yield return StandUp(LocalPc(), OnGround(_mlC + new Vector3(-6f, 0f, -8f)), _mlC);
            yield return MkGuestAt(view, _mlC, 4f);

            // The rest has no near loads, whose empty list the field's other lists are held against.
            if (rest)
            {
                yield return JointTell($"census:{FarN(_mlC.x)}:{FarN(_mlC.z)}:90", 3f);
                yield return MlList("base-field", _mlC);
            }
            var pieces = MlPieces();
            yield return Guard("maploads rows 1 to 4", MlPieceRows(pieces, rest), 900f);
            yield return MlGone(2);
            // Row 4 left the friend in the garage's place, beside where a thing comes.
            yield return StandUp(LocalPc(), OnGround(_mlC + new Vector3(-6f, 0f, -8f)), _mlC);
            yield return MkGuestAt(view, _mlC, 4f);

            // 5 and 6: near the host.
            if (!rest)
            {
                foreach (var (n, perFrame) in new[] { (100, 8), (200, 8), (500, 2), (500, 8) })
                {
                    yield return Guard($"maploads load {n}", MlLoad($"near{n}-{perFrame}", MlMany(spots, n), _mlC), 150f);
                    yield return Guard($"maploads remove {n}", MlRemove($"gone{n}-{perFrame}", perFrame, _mlC), 90f);
                }
                yield return Guard("maploads load again", MlLoad("again500", MlMany(spots, 500), _mlC), 150f);
                yield return MlGone(8);
            }

            // 7: the friend far from the host.
            if (far.Ok)
            {
                yield return StandUp(LocalPc(), OnGround(_mlC + new Vector3(-6f, 0f, -8f)), _mlC);
                yield return MkGuestAt(_mlFar, _mlFar + Vector3.forward, 10f);
                MlCheck("row 7: the friend is 800 m or more from the host",
                    Vector3.Distance(LocalPc().GetPlayerTransform().position, FarGuestAt()) >= 800f ? null : "he is not");
                foreach (int n in new[] { 100, 200, 500 })
                {
                    yield return Guard($"maploads far {n}", MlLoad($"far{n}", MlMany(farSpots, n), _mlFar), 180f);
                    yield return Guard($"maploads far remove {n}", MlRemove($"fargone{n}", 8, _mlFar), 90f);
                }
                yield return MkGuestAt(view, _mlC, 8f);
            }

            if (!rest)
            {
                yield return Guard("maploads row 8", MlJoining(MlSpots(_mlC, clear: true)), 600f);
                yield return MlGone(8);
                yield return Guard("maploads row 9", MlAway(), 300f);
                yield return MlGone(2);
            }
            yield return MlList("end", _mlC);
        }

        private IEnumerator MlLoad(string label, List<MlRecord> records, Vector3 centre)
        {
            yield return JointTell($"census:{FarN(centre.x)}:{FarN(centre.z)}:90", 3f);
            yield return MlList("base-" + label, centre);
            FarMark();
            MlSay($"load {label} start n={records.Count}");
            float t0 = Time.realtimeSinceStartup;
            MlWrite(records);
            var o = new Outcome();
            yield return Until(() => MlHave() == records.Count, 90f, o);
            float took = Time.realtimeSinceStartup - t0;
            MlSay($"load {label} host have={MlHave()} seconds={FarN(took)} all={o.Ok} {FarCost()}");
            MlCheck($"load {label}: all stand on the host", MapLoadsRules.AllThere(MlHave(), records.Count));
            yield return Wait(10f);
            MlSay($"load {label} done");
            MlExpect("list-" + label, records);
            yield return MlList("list-" + label, centre);
        }

        // Unloading: the mod forgets the things (they stay), then they're deleted `perFrame` a frame.
        private IEnumerator MlForget(int perFrame, Outcome o)
        {
            var going = _farPlaced.Values.Where(x => x.IsValid).ToList();
            bool saved = _store.Save(RundEmpty());
            _store.Flush();
            StoreDo("UnloadNow");
            StoreDo("LoadNow");
            _far.Clear();
            int most = 0;
            foreach (var chunk in Enumerable.Range(0, (going.Count + perFrame - 1) / perFrame))
            {
                foreach (var x in going.Skip(chunk * perFrame).Take(perFrame))
                    if (x.IsValid && !x.Delete()) most++;
                yield return null;
            }
            o.Ok = saved && most == 0;
        }

        private IEnumerator MlGone(int perFrame)
        {
            var o = new Outcome();
            yield return MlForget(perFrame, o);
            yield return Wait(3f);
        }

        private IEnumerator MlRemove(string label, int perFrame, Vector3 centre)
        {
            int n = MlOurs();
            FarMark();
            MlSay($"remove {label} start n={n} perFrame={perFrame}");
            float t0 = Time.realtimeSinceStartup;
            var o = new Outcome();
            yield return MlForget(perFrame, o);
            MlSay($"remove {label} host seconds={FarN(Time.realtimeSinceStartup - t0)} {FarCost()}");
            MlCheck($"remove {label}: every thing was deleted", n > 0 && o.Ok ? null : $"{n} things, ok {o.Ok}");
            yield return Wait(8f);
            MlSay($"remove {label} done");
            yield return MlList(label, centre);
        }

        private IEnumerator MlJoining(Vector3[] spots)
        {
            var records = MlPieces().Concat(MlMany(spots, MapLoadsRules.JoinMany)).ToList();
            yield return JointTell("leave:10", 0f);
            var o = new Outcome();
            yield return Until(() => !Net.HasGuests, 60f, o);
            MlCheck("row 8: the friend left", o.Ok ? null : "he is still here");
            if (!o.Ok) yield break;
            yield return Until(() => Net.HasGuests, 180f, o);
            MlCheck("row 8: the friend connects again", o.Ok ? null : "nobody came");
            if (!o.Ok) yield break;
            MlSay($"load join start n={records.Count} character={(bool)FarGuest()}");
            MlWrite(records);
            // His character the frame it appears: what stands then says whether he came in the middle.
            var inAgain = new Outcome();
            yield return Until(() => FarGuest(), 180f, inAgain);
            MlSay($"join character have={MlHave()}");
            if (inAgain.Ok) yield return Wait(5f);
            MlSay($"join character after={inAgain.Seconds:F0} hostHave={MlHave()}");
            MlCheck("row 8: the friend is back", inAgain.Ok ? null : "no character");
            yield return Until(() => MlHave() == records.Count, 60f, o);
            MlCheck("row 8: all stand on the host", MapLoadsRules.AllThere(MlHave(), records.Count));
            yield return Wait(5f);
            MlSay("load join done");
            yield return MkGuestAt(OnGround(_mlC + new Vector3(8f, 0f, -8f)), _mlC, 4f);
            MlExpect("list-join", records);
            yield return MlList("list-join", _mlC);
        }

        private IEnumerator MlAway()
        {
            var pieces = MlPieces();
            var o = new Outcome();
            yield return MlLoad("away-before", pieces, _mlC);
            // The far site of row 7; with none, the road.
            var away = _mlFar != Vector3.zero ? _mlFar : GlRoad + Flat2D(GlRoadFar - GlRoad).normalized * 60f;
            yield return Travel(away.x, away.z, () => Ground(away.x, away.z), o);
            var there = LocalPc().GetPlayerTransform().position;
            yield return MkGuestAt(there + new Vector3(3f, 0f, 0f), there, 5f);
            MlCheck("row 9: both are over 300 m away",
                Flat2D(there - _mlC).magnitude > 300f && Flat2D(FarGuestAt() - _mlC).magnitude > 300f ? null : $"{FarV(there)} {FarV(FarGuestAt())}");
            yield return Wait(20f);
            MlSay($"away hostHave={MlHave()}");
            MlCheck("row 9: the pieces went while both were away", MlHave() == 0 ? null : MlHave() + " still there");
            yield return Travel(_mlC.x, _mlC.z, () => Ground(_mlC.x, _mlC.z), o);
            yield return StandUp(LocalPc(), OnGround(_mlC + new Vector3(-6f, 0f, -8f)), _mlC);
            yield return MkGuestAt(OnGround(_mlC + new Vector3(8f, 0f, -8f)), _mlC, 10f);
            MlCheck("row 9: the pieces are there again", MapLoadsRules.AllThere(MlHave(), pieces.Count));
            MlExpect("list-back", pieces);
            yield return MlList("list-back", _mlC);
        }
    }
}
