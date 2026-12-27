// Run B section 8, the cases from the review before the run: a traffic light and a
// pet bed away and back, one each, also a broken traffic light; a pet whose bed is deleted; what lit looks-only things
// cost at night.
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
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string SbTraffic = "3b6c9ca77553d2c448eb1e98dcb9f245", SbPetBed = "4459566eaae452c4491dbd2c6486407e";

        // The small looks-only things whose prefab has a light (catalogue-scan/prefabs.json).
        private static readonly string[] SbLitIds =
        {
            "3cae3ddfb17fc5e4ab2c61fafe5b273c", "3a9abd42c025fd94b9713bf63a4dcfe6", "8890ab55a955ca9488704edcba81e4ef",
            "21236201210b1554086fe7924e3998d5", "943dacb7c2959a04f9986d2d6bff806b", "f009c72ac47b0fe419268d18deb338c0",
            "ce778c9cbad42f04ab1cf31da6659aab", "cfcc5d5a38bcab245b29f2afa72f248f",
        };

        private static float SbFlat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        /// <summary>Every one in the scene within 3 m, the switched-off ones too: the mod's handles don't see those.</summary>
        private static List<T> SbAround<T>(Vector3 at) where T : Component =>
            UnityEngine.Object.FindObjectsOfType<T>(true).Where(c => c != null && SbFlat(c.transform.position, at) < 3f).ToList();

        /// <summary>The lamp posts that can be run over within 3 m, in the scene, the switched-off ones too.</summary>
        private static List<GameObject> SbPosts(Vector3 at) =>
            UnityEngine.Object.FindObjectsOfType<Transform>(true)
                .Where(t => t != null && SbFlat(t.position, at) < 3f)
                .SelectMany(t => ModInterop.Components(t.gameObject, typeof(DynamicObject).Assembly.GetType("DestructibleStaticProp"), true))
                .Select(c => c.gameObject).Distinct().ToList();

        private static string SbCounted<T>(Vector3 at) where T : Component
        {
            var all = SbAround<T>(at);
            return $"{all.Count} in the scene, {all.Count(c => c.gameObject.activeInHierarchy)} switched on"
                + (all.Count > 0 ? $", {Vector3.Distance(all[0].transform.position, at):F2} m from its place" : "");
        }

        private static bool SbOnlyOne<T>(Vector3 at, string key) where T : Component
        {
            var all = SbAround<T>(at);
            return all.Count == 1 && all[0].gameObject.activeInHierarchy && Vector3.Distance(all[0].transform.position, at) <= 0.1f
                && NewOnes().Count(n => n.Origin.PrefabId == key && SbFlat(n.GameObject.transform.position, at) < 3f) == 1;
        }

        /// <summary>Taken and put down near the builder; null when it doesn't stand.</summary>
        private IEnumerator SbStand(ModPlayer p, CatalogueItem item, Vector3 offset, string what, List<ModWorldObject> got)
        {
            yield return SbTake(p, item);
            var o = BuildMode.HeldBy(p);
            if (o != null) yield return SbPut(p, OnGround(_field + offset), what);
            yield return Wait(1.5f);
            bool stands = o != null && o.IsValid && !o.IsHeld;
            Check($"runb standing: {what} stands", stands);
            got.Add(stands ? o : null);
        }

        // ------------------------------------------------------------------ away and back, one of each

        private IEnumerator SbAwayOne(bool withLamp)
        {
            if (!RunbReady("standing away")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            var light = SbItem(SbTraffic);
            var bed = SbItem(SbPetBed);
            if (!at.Ok || light == null || bed == null) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return SbStand(p, light, new Vector3(-5f, 0f, 5f), "the traffic light", got);
            yield return SbStand(p, light, new Vector3(5f, 0f, 5f), "the traffic light to run over", got);
            yield return SbStand(p, bed, new Vector3(0f, 0f, 7f), "the pet bed", got);
            var post = withLamp ? SbItem(SbLamp) : null;
            if (post != null) yield return SbStand(p, post, new Vector3(0f, 0f, -6f), "the lamp post to run over", got);
            if (got.Any(o => o == null)) { yield return RunbEmpty(); yield break; }
            var postAt = post != null ? got[3].GameObject.transform.position : Vector3.zero;
            var lightAt = got[0].GameObject.transform.position;
            var brokenAt = got[1].GameObject.transform.position;
            var bedAt = got[2].GameObject.transform.position;
            Check("runb standing: before going away there is one of each",
                SbOnlyOne<TrafficLight>(lightAt, SbTraffic) && SbOnlyOne<TrafficLight>(brokenAt, SbTraffic) && SbOnlyOne<PetBed>(bedAt, SbPetBed),
                $"light: {SbCounted<TrafficLight>(lightAt)}; to break: {SbCounted<TrafficLight>(brokenAt)}; bed: {SbCounted<PetBed>(bedAt)}");
            if (Flying(p)) yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 6f)) + Vector3.up);
            yield return Shot("runb-stand-away-before");

            int postParts = post != null ? SbPosts(postAt).Count : 0;   // of the one that stands
            var lines = RunaSnapshot();
            var prop = got[1].GameObject.GetComponentInChildren<TrafficLight>(true);
            var hit = AccessTools.Method(typeof(TrafficLight), "Break");
            if (prop == null || hit == null) Check("runb standing: the traffic light can be run over", false, $"part {prop != null}, method {hit != null}");
            else
            {
                // What a car's hit ends in (TrafficLight.OnTrafficLightCollisionEnter).
                hit.Invoke(prop, new object[] { Vector3.forward * 8f });
                var gone = new Outcome();
                yield return RunaWait(() => SbAround<TrafficLight>(brokenAt).All(l => !l.gameObject.activeInHierarchy), 10f, "the broken traffic light to go", gone);
                Check("runb standing: run over, the traffic light is gone and its record stays", gone.Ok && RunaSame(lines, RunaSnapshot()),
                    $"{SbCounted<TrafficLight>(brokenAt)}; {RunaDiff(lines)}");
                yield return Wait(12f);   // the falling version goes by itself
                Info($"[runb] broken traffic light, 12 s later: {SbCounted<TrafficLight>(brokenAt)}");
            }

            if (post != null)
            {
                var type = typeof(DynamicObject).Assembly.GetType("DestructibleStaticProp");
                var go = got[3].GameObject;
                var part = ModInterop.Components(go, type, true).FirstOrDefault();
                var smash = type == null ? null : AccessTools.Method(type, "Break");
                if (part == null || smash == null) Check("runb standing: the lamp post can be run over", false, $"part {part != null}, method {smash != null}");
                else
                {
                    smash.Invoke(part, new object[] { Vector3.forward * 8f, false, null });
                    var gone = new Outcome();
                    yield return RunaWait(() => !got[3].IsValid && (go == null || !go.activeInHierarchy), 20f, "the broken lamp post to go", gone);
                    Check("runb standing: run over, the lamp post is gone and its record stays", gone.Ok && RunaSame(lines, RunaSnapshot()), RunaDiff(lines));
                    yield return Shot("runb-stand-broken");
                    yield return Wait(12f);
                }
            }

            BuildMode.CameraOf(p)?.Stop();
            yield return GoHome(at);
            if (!at.Ok) { Check("runb standing: home is reached", false, at.Detail); yield break; }
            float away = SbFlat(LocalPc().GetPlayerTransform().position, lightAt);
            Check("runb standing: the player is over 250 m away", away > 250f, $"{away:F0} m");
            yield return Wait(10f);
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => SbAround<TrafficLight>(lightAt).Count > 0 && SbAround<TrafficLight>(brokenAt).Count > 0 && SbAround<PetBed>(bedAt).Count > 0,
                30f, "the two traffic lights and the pet bed to be there again");
            yield return Wait(8f);   // past the 5 s after which a switched-off one is removed: a second one would show by now
            Check("runb standing: away and back, exactly one traffic light, in its place", SbOnlyOne<TrafficLight>(lightAt, SbTraffic), SbCounted<TrafficLight>(lightAt));
            Check("runb standing: away and back, exactly one of the run-over traffic light, in its place", SbOnlyOne<TrafficLight>(brokenAt, SbTraffic),
                SbCounted<TrafficLight>(brokenAt));
            Check("runb standing: away and back, exactly one pet bed, in its place", SbOnlyOne<PetBed>(bedAt, SbPetBed), SbCounted<PetBed>(bedAt));
            if (post != null)
            {
                var posts = SbPosts(postAt);
                Check("runb standing: away and back, exactly one of the run-over lamp post, in its place",
                    postParts > 0 && posts.Count == postParts && posts.All(g => g.activeInHierarchy) && NewOnes().Count(n => n.Origin.PrefabId == SbLamp && SbFlat(n.GameObject.transform.position, postAt) < 3f) == 1,
                    $"{posts.Count} in the scene ({postParts} before), {posts.Count(g => g.activeInHierarchy)} switched on");
            }
            int records = post == null ? 3 : 4;
            Check($"runb standing: away and back, the {records} records are the same", SbRecords() == records && RunaSame(lines, RunaSnapshot()), $"{SbRecords()}; {RunaDiff(lines)}");
            p = Player(0);
            if (Flying(p)) yield return LookAt(p, OnGround(_field + new Vector3(0f, 0f, 6f)) + Vector3.up);
            yield return Shot("runb-stand-away-after");
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ a pet whose bed is deleted

        private static void SbPetUntested(string why) => Info("[runb] NOT TESTED: a pet follows again when its bed is deleted: " + why);

        /// <summary>
        /// The new world has no pet. A real one is spawned for the player and set up with Pet.Setup only: the player's own way
        /// (PlayerControllerPet) tries the first-pet achievement. It sits in the bed through the game's AssignPet.
        /// </summary>
        private IEnumerator SbPetInBed()
        {
            if (!RunbReady("standing pet")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            var item = SbItem(SbPetBed);
            if (!at.Ok || item == null) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return SbStand(p, item, new Vector3(0f, 0f, 7f), "the pet bed", got);
            var o = got[0];
            var bed = o == null ? null : o.GameObject.GetComponentInChildren<PetBedActionInteract>(true);
            if (bed == null) { SbPetUntested("no pet bed that takes a pet stands"); yield break; }
            var bedAt = o.GameObject.transform.position;

            string no = RunaRefusal();
            var spawn = ModInterop.Method(typeof(NetworkPrefab), "SpawnNetworkPrefab",
                typeof(AssetReference), typeof(Action<HawkNetworkBehaviour>), typeof(Vector3?), typeof(Quaternion?));
            var pets = UnitySingleton<PetManager>.InstanceExists ? UnitySingleton<PetManager>.Instance.GetAllPets() : null;
            if (no != null || spawn == null || pets == null || pets.Length == 0)
            {
                SbPetUntested(no ?? (spawn == null ? "no way to spawn one" : "the game lists no pet"));
                yield return RunbEmpty();
                yield break;
            }

            var pc = LocalPc();
            BuildMode.CameraOf(p)?.Stop();
            var beside = OnGround(bedAt + new Vector3(3f, 0f, -2f));
            yield return StandUp(pc, beside, bedAt);
            HawkNetworkBehaviour made = null;
            bool back = false, late = false;
            try
            {
                ModInterop.Call(spawn, null, pets[0].prefab, (Action<HawkNetworkBehaviour>)(nb =>
                {
                    back = true;
                    made = nb;
                    if (late && nb != null && nb.networkObject != null) nb.networkObject.Destroy();
                }), OnGround(bedAt + new Vector3(2f, 0f, -1f)) + Vector3.up * 0.2f, Quaternion.identity);
                yield return RunaWait(() => back, 20f, "a pet to be spawned");
                late = !back;
                var pet = made == null ? null : made.GetComponent<Pet>();
                var movement = pet == null ? null : pet.GetPetMovement();
                if (movement == null) { SbPetUntested("no pet came"); yield break; }
                pet.Setup(pc);
                yield return Wait(2f);
                bool followed = movement.IsPetFollowing();
                bed.AssignPet(pet);
                yield return Wait(2f);
                if (!followed || !bed.IsPetInBed(pet) || movement.IsPetFollowing())
                {
                    SbPetUntested($"the pet didn't get into the bed (followed {followed}, in bed {bed.IsPetInBed(pet)}, follows {movement.IsPetFollowing()})");
                    yield break;
                }
                yield return Shot("runb-stand-pet-in-bed");

                var flying = new Outcome();
                yield return Begin(p, flying);
                if (!flying.Ok) yield break;
                yield return SbPress(p, o, ModFlyButton.Extra1);
                yield return Wait(0.5f);
                bool pressed = KitProbe.Press(p, "Delete");
                yield return Wait(1.5f);
                KitProbe.Window(p)?.Close();
                if (!pressed || o.IsValid) { Check("runb standing: the bed with a pet in it is deleted", false, $"pressed {pressed}, valid {o.IsValid}"); yield break; }
                Check("runb standing: the bed is deleted and the pet follows again", pet != null && movement.IsPetFollowing(), $"follows {pet != null && movement.IsPetFollowing()}");
                BuildMode.CameraOf(p)?.Stop();
                yield return StandUp(pc, OnGround(_field + new Vector3(0f, 0f, -8f)), _field);
                Func<float> apart = () => pet == null ? -1f : SbFlat(pet.transform.position, pc.GetPlayerCharacter().GetCenterFeetPosition());
                yield return RunaWait(() => apart() >= 0f && apart() < 4.5f, 15f, "the pet to come to its player");
                Check("runb standing: after its bed went the pet walks to its player", apart() >= 0f && apart() < 4.5f, $"{apart():F1} m apart");
                yield return Shot("runb-stand-pet-follows");
            }
            finally
            {
                late = true;
                if (made != null && made.networkObject != null) made.networkObject.Destroy();
            }
            yield return RunbEmpty();
        }

        // ------------------------------------------------------------------ lit looks-only things at night

        /// <summary>
        /// 40 looks-only things with lights in view at night, against the same view with their renderers and lights off: in
        /// turns and short windows as RunaFrameTimes does, two of them without. A number, never a FAIL.
        /// </summary>
        private IEnumerator SbLitFrames()
        {
            if (!RunbReady("standing lit")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var items = SbLitIds.Select(SbItem).Where(i => i != null).ToList();
            if (items.Count == 0) yield break;
            var records = new StringBuilder();
            for (int n = 0; n < 40; n++)
            {
                var item = items[n % items.Count];
                var spot = OnGround(_field + new Vector3((n % 8 - 3.5f) * 5f, 0f, 8f + n / 8 * 5f));
                records.Append(RunaLine("st-lit-" + n, item.Key, item.Name, spot + Vector3.up * 0.05f)).Append(n < 39 ? "," : "");
            }
            float speed = DayNightCycle.InstanceExists ? DayNightCycle.Instance.GetSpeed() : 1f;
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var renderers = new List<Renderer>();
            var lights = new List<Light>();
            try
            {
                yield return SetHour(270f);
                var p = Player(0);
                yield return FlyTo(p, _field + new Vector3(0f, 18f, -14f), 15f);
                yield return LookAt(p, _field + new Vector3(0f, 0f, 18f));
                Check("runb standing: 40 records of lit things are written", UseFile(WithRecords(CleanText(), records)));
                yield return RunaWait(() => NewOnes().Count >= 40, 60f, "40 things with lights to come");
                yield return Wait(8f);
                var copies = NewOnes().Select(n => n.GameObject).ToList();
                renderers = copies.SelectMany(g => g.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList();
                lights = copies.SelectMany(g => g.GetComponentsInChildren<Light>()).Where(l => l.enabled).ToList();
                int lit = copies.Count(g => g.GetComponentsInChildren<Light>().Any(l => l.isActiveAndEnabled && l.intensity > 0f));
                RunaValue("lit looks-only things", $"{lit} lit of {copies.Count}, {lights.Count} lights", "about 40");
                yield return Shot("runb-stand-lit-night");

                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                // 0 and 1: without them, twice. 2: with them. Every order twice.
                var orders = new[] { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
                var noise = new List<float>();
                var cost = new List<float>();
                for (int round = 0; round < 12; round++)
                {
                    var medians = new float[3];
                    foreach (int state in orders[round % orders.Length])
                    {
                        foreach (var r in renderers) if (r != null) r.enabled = state == 2;
                        foreach (var l in lights) if (l != null) l.enabled = state == 2;
                        var frames = new List<float>();
                        float t0 = Time.realtimeSinceStartup;
                        while (Time.realtimeSinceStartup - t0 < 2f)
                        {
                            yield return null;
                            if (Time.realtimeSinceStartup - t0 >= 0.5f) frames.Add(Time.unscaledDeltaTime * 1000f);
                        }
                        medians[state] = RunaMedian(frames);
                    }
                    noise.Add(medians[1] - medians[0]);
                    cost.Add(medians[2] - (medians[0] + medians[1]) / 2f);
                    Info($"[runb] lit round {round + 1}: without {medians[0]:F1} and {medians[1]:F1} ms, with {medians[2]:F1} ms");
                }
                var still = RunaSpread(noise);
                var added = RunaSpread(cost);
                RunaValue("lit things, frame noise, without against without, ms", $"median {still.median:F2}, middle half {still.low:F2} to {still.high:F2}", "width 2");
                RunaValue("frame cost of the lit things ms", $"median {added.median:F2}, middle half {added.low:F2} to {added.high:F2}", "reported");
                if (still.high - still.low > 2f) Info($"[runb] the lit things' frame cost NOT MEASURABLE here: without against without spreads {still.high - still.low:F1} ms");
            }
            finally
            {
                foreach (var r in renderers) if (r != null) r.enabled = true;
                foreach (var l in lights) if (l != null) l.enabled = true;
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
                if (DayNightCycle.InstanceExists) { DayNightCycle.Instance.SetTimeOfDay(90f); DayNightCycle.Instance.SetSpeed(speed); }
            }
            yield return RunbEmpty();
        }
    }
}
