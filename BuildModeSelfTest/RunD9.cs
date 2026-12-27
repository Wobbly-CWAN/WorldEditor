// Run D, section 9: what section 8 built, if it was asked for, and a scene of its own on the
// decks at sea, loaded again. From 350 m away and back, and after a save and a reload of the world: every pose within 1 mm
// and 0.1 degrees (cars within 0.5 m as they stand), nothing twice, and the leaning chair still leans.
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
        private const float RundAway = 350f;

        private IEnumerator RundReload()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund 9", at);
            if (!at.Ok) yield break;
            bool all = true;
            // Section 8's scene is on land, so it goes first; then our own on the decks.
            if (RunDWords.Asked(Words).Contains(8))
            {
                if (!_rundScenes.TryGetValue(8, out var tuned))
                {
                    Check("rund 9: section 8 left its scene to load again", false, "it didn't get that far");
                    all = false;
                }
                else
                {
                    var done = new Outcome();
                    yield return RundLoadScene("rund 9, section 8's", tuned, done);
                    all &= done.Ok;
                }
            }
            _rundStand = new Vector3(0f, 0f, -10f);
            yield return RundSeaGround("rund 9", at);
            if (!at.Ok) yield break;
            var scene = new RundScene();
            var made = new Outcome();
            yield return RundOwnScene(scene, made);
            if (made.Ok) yield return RundLoadScene("rund 9, its own", scene, made);
            _rundDone = all && made.Ok;
        }

        private IEnumerator RundOwnScene(RundScene scene, Outcome result)
        {
            result.Ok = false;
            var chairItem = RundByKey(RundHutChair);
            if (chairItem == null) { Check("rund 9: the Build menu has a chair", false); yield break; }
            var origin = RundSite0 + new Vector3(-6f, 0f, 4f);
            if (!RundFlat(origin, -3f, 3f, -3f, 3f, out _, out float highest)) { Check("rund 9: no level ground", false, $"at {origin:F1}"); yield break; }
            var first = new Vector3(origin.x, highest + 0.5f, origin.z);
            var spin = Quaternion.Euler(0f, 30f, 0f);
            var lines = new StringBuilder();
            RundFloorLine(lines, "st-rund9-f", first, 30f);
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            for (int i = 0; i < 4; i++)
                RundLine(lines, "st-rund9-w" + i, "wall", first + spin * sides[i] * (i == 0 ? 2.07f : 2f), 30f + 90f * i, 4f, 4f, 0.25f);
            // The first wall says which floor it belongs to: it's 7 cm out of the slot.
            var text = lines.ToString().Replace("\"id\":\"st-rund9-w0\",", "\"id\":\"st-rund9-w0\",\"with\":\"st-rund9-f\",");
            var spot = OnGround(first + new Vector3(8f, 0f, 0f)) + Vector3.up * 0.3f;
            var rot = Quaternion.Euler(40f, 0f, 0f);
            text += ",{\"id\":\"st-rund9-chair\",\"kind\":\"prop\",\"key\":\"" + chairItem.Key + "\",\"name\":\"" + chairItem.Name + "\",\"pos\":["
                + Numbers(spot.x, spot.y, spot.z) + "],\"rot\":[" + Numbers(rot.x, rot.y, rot.z, rot.w) + "],\"physics\":false}";
            Check("rund 9: its own scene is written", UseFile(WithRecords(RundBaseText(), new StringBuilder(text))));
            var ids = RunaRecords().Select(r => r.Id).ToList();
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 40f, "the planted scene");
            yield return Wait(3f);
            int own = RundOwnIds().Count;
            result.Ok = own == 6 && ids.All(i => RundLive(i) != null);
            Check("rund 9: its own six things stand on the decks", result.Ok,
                $"{own} of its own, {ids.Count(i => RundLive(i) != null)} of {ids.Count} with the decks");
            if (!result.Ok) yield break;
            scene.Text = FileText();
            scene.Site = first;
            scene.Sea = true;
            scene.Poses = RundPoses(ids);
            scene.LeaningId = "st-rund9-chair";
            scene.Games = new List<RundGame>();
        }

        private IEnumerator RundLoadScene(string what, RundScene scene, Outcome result)
        {
            result.Ok = false;
            var p = Player(0);
            KitProbe.Window(p)?.Close();
            var ids = scene.Poses.Select(x => x.Id).ToList();
            BuildMode.CameraOf(p)?.Stop();
            UseFile(RundEmpty());
            var reached = new Outcome();
            yield return RundStandAt(scene, reached);
            if (!reached.Ok) { Check($"{what} scene: its place is reached", false, reached.Detail); yield break; }
            foreach (var g in scene.Games)
                if (!_rundGames.Contains(g)) _rundGames.Add(g);
            Check($"{what} scene is written", UseFile(scene.Text));
            var loaded = new Outcome();
            yield return RundAllLive(ids, loaded);
            Check($"{what} scene: all {ids.Count} things load", loaded.Ok, loaded.Detail);
            if (!loaded.Ok) yield break;
            RundSceneRight(what + " scene, loaded", scene);

            // ---- 350 m away, and back ----
            var places = new[] { new Vector3(Far.x, 0f, Far.y), new Vector3(CouchAt.x, 0f, CouchAt.z), scene.Site + Vector3.right * RundAway, scene.Site + Vector3.left * RundAway };
            bool left = false;
            foreach (var place in places)
            {
                if (new Vector2(place.x - scene.Site.x, place.z - scene.Site.z).magnitude < RundAway) continue;
                yield return Travel(place.x, place.z, () => Ground(place.x, place.z), reached);
                if (reached.Ok) { left = true; break; }
            }
            Check($"{what} scene: the player goes 350 m away", left, reached.Detail);
            if (!left) yield break;
            yield return Wait(8f);
            var built = RunaBuilt();
            Check($"{what} scene: from there nothing of it is built", ids.Count(built.Has) == 0, $"{ids.Count(built.Has)} shapes still standing");
            yield return RundStandAt(scene, reached);
            if (!reached.Ok) { Check($"{what} scene: its place is reached again", false, reached.Detail); yield break; }
            yield return RundAllLive(ids, loaded);
            Check($"{what} scene: all of it loads again on the way back", loaded.Ok, loaded.Detail);
            if (!loaded.Ok) yield break;
            RundSceneRight(what + " scene, after going away and back", scene);

            // ---- save and load ----
            var reloaded = new Outcome();
            yield return RundWorldAgain(reloaded);
            if (!reloaded.Ok) { Check($"{what} scene: the world loads again", false, reloaded.Detail); yield break; }
            yield return RundStandAt(scene, reached);
            if (!reached.Ok) { Check($"{what} scene: its place is reached after the reload", false, reached.Detail); yield break; }
            yield return RundAllLive(ids, loaded);
            Check($"{what} scene: all of it loads after a save and reload", loaded.Ok, loaded.Detail);
            if (!loaded.Ok) yield break;
            RundSceneRight(what + " scene, after a save and reload", scene);
            result.Ok = true;

            // The game's own things go home before the file is emptied.
            yield return Guard($"{what} scene: putting the game's own back", RundPutBack(9), 90f);
            UseFile(RundEmpty());
            yield return Wait(2f);
        }

        /// <summary>
        /// On the ground 18 m in front of the place: clear of what was built there. At sea the decks come from the file, so
        /// it is a box of our own beside them.
        /// </summary>
        private IEnumerator RundStandAt(RundScene scene, Outcome result)
        {
            if (scene.Sea) { yield return SeaGo(RundSite0 + new Vector3(-32f, 0f, 0f), true, result); yield break; }
            float x = scene.Site.x, z = scene.Site.z - 18f;
            yield return Travel(x, z, () => Ground(x, z), result);
        }

        private IEnumerator RundAllLive(List<string> ids, Outcome result)
        {
            yield return RunaWait(() => ids.All(i => RundLive(i) != null), 60f, "the scene to load");
            yield return Wait(8f);   // cars and loose things come to rest
            int live = ids.Count(i => RundLive(i) != null);
            result.Ok = live == ids.Count;
            result.Detail = $"{live} of {ids.Count}";
        }

        private void RundSceneRight(string what, RundScene scene)
        {
            RundCompare($"{what}: every pose within 1 mm and 0.1 degrees", scene.Poses);
            var ours = NewOnes().Where(o => o.IsValid).ToList();
            var twice = new List<string>();
            for (int i = 0; i < ours.Count; i++)
                for (int j = i + 1; j < ours.Count; j++)
                    if (ours[i].Origin.PrefabId == ours[j].Origin.PrefabId
                        && Vector3.Distance(ours[i].GameObject.transform.position, ours[j].GameObject.transform.position) < 0.05f)
                        twice.Add(Overlay.NameOf(ours[i]));
            Check($"{what}: nothing is there twice", twice.Count == 0, $"{twice.Count} doubles of {ours.Count}: {string.Join(", ", twice.Take(6).ToArray())}");
            if (scene.LeaningId == null) return;
            var chair = RundLive(scene.LeaningId);
            Check($"{what}: the leaning chair still leans 40 degrees", Mathf.Abs(RundLean(chair) - 40f) <= 0.5f, $"{RundLean(chair):F2} deg");
        }

        /// <summary>Saved, left and entered again; the store and its file are looked up anew.</summary>
        private IEnumerator RundWorldAgain(Outcome result)
        {
            yield return CatReload();
            ComputeMask();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            result.Ok = _store != null && _catStop == null;
            result.Detail = _catStop ?? (_store == null ? "no store" : "loaded");
            if (_store != null) _file = StorePath();
        }
    }
}
