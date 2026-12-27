// Run D, the mission mark: placed objects carry our asset id, also after a save and a reload, so
// the game's missions don't take them. Nothing here calls a game method that could give a reward: what is checked is what
// the game reads before one (components, asset ids, and our check in front of four methods). Achievements stay blocked as
// the second net. MapOverlay.Placed is read by reflection, so a build without it is a FAIL, not a compile error.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>The number the section's lines go under; past RunDWords' list, which it isn't part of.</summary>
        private const int RundMarkNumber = 12;

        private const string RundMoneyBag = "46352a69b4f986940bf8a1677107f68a";
        private const string RundBankCard = "b194eeef2ab06d448983d181d9ebda07";
        private const string RundTnt = "a4698caf71b91d242a93797c3d7a016f";
        private const string RundMovingBlock = "bbef9df99c89d6a499f2f63fe61965c9";
        private const string RundToxic = "9cb4f7bc8d0a9324093abf38b41e685b";
        private const string RundBucket = "02d6e8e8ad9b0f74d8587014ad72c63b";
        private const string RundLamp = "e1b17be1bdf2c3e4cb82ae9985aab457";
        private const string RundHydrant = "d640ca176c8536040aded4c2dc0fe3fa";

        private static Type RundPlacedType => typeof(Overlay).Assembly.GetType("MapOverlay.Placed");

        private const BindingFlags RundAll = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        private static object RundPlacedValue(string name)
        {
            var type = RundPlacedType;
            if (type == null) return null;
            var f = type.GetField(name, RundAll);
            if (f != null) return f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null);
            return type.GetProperty(name, RundAll)?.GetValue(null);
        }

        /// <summary>No asset id of the game's: none at all, or our mark.</summary>
        private static bool RundNoRealId(HawkNetworkBehaviour b)
        {
            var id = b.GetAssetIdRaw();
            return string.IsNullOrEmpty(id) || id == RundPlacedValue("Mark") as string;
        }

        private sealed class RundPlacedThing
        {
            internal string Name, Kind, Id, Key;
        }

        /// <summary>Taken and put down through Overlay as player 1's, its record's id noted; a FAIL when it isn't.</summary>
        private IEnumerator RundPlaceThing(string key, string kind, Vector3 at, List<RundPlacedThing> got)
        {
            var item = Catalogue.Find(key);
            if (item == null) { Check($"rund mark: the catalogue has {key}", false); yield break; }
            var rot = Quaternion.identity;
            bool answered = false;
            ModWorldObject o = null;
            Overlay.Take(item.Key, at + Vector3.up, rot, (r, x) => { answered = true; o = x; });
            yield return RunaWait(() => answered && (o == null || o.IsReady || o.IsHeld), 25f, "a " + item.Name);
            if (o == null || !o.IsValid) { Check($"rund mark: a {item.Name} is made", false, answered ? "the game gave nothing" : "no answer"); yield break; }
            if (!o.IsHeld) o.Hold();
            var box = o.LocalBox;
            var moved = new Outcome();
            yield return RunaMove(o, new Vector3(at.x, at.y - box.min.y + 0.05f, at.z), rot, Player(0), moved);
            if (!moved.Ok) { Check($"rund mark: a {item.Name} is put down", false, moved.Detail); Overlay.Discard(o); yield break; }
            yield return Wait(1f);
            var id = Overlay.IdFor(o);
            Check($"rund mark: the {item.Name} has a record", id != null, Named(o));
            if (id != null) got.Add(new RundPlacedThing { Name = item.Name, Kind = kind, Id = id, Key = item.Key });
        }

        private void RundMarked(string when, IList<RundPlacedThing> things)
        {
            var mark = RundPlacedValue("Mark") as string;
            var type = RundPlacedType;
            var isIt = type?.GetMethod("Is", RundAll, null, new[] { typeof(HawkNetworkBehaviour) }, null);
            foreach (var kind in new[] { "loose", "standing", "vehicle" })
            {
                var wrong = new List<string>();
                var of = things.Where(t => t.Kind == kind).ToList();
                foreach (var t in of)
                {
                    var o = RundLive(t.Id);
                    if (o == null) { wrong.Add(t.Name + " isn't there"); continue; }
                    var all = o.GameObject.GetComponentsInChildren<HawkNetworkBehaviour>(true);
                    if (all.Length == 0) { wrong.Add(t.Name + " has no network script to mark"); continue; }
                    var off = all.Where(b => b.GetAssetIdRaw() != mark).Select(b => "'" + b.GetAssetIdRaw() + "'").ToArray();
                    if (off.Length > 0) wrong.Add($"{t.Name} carries {string.Join(", ", off)}");
                    else if (isIt == null || !(bool)isIt.Invoke(null, new object[] { all[0] })) wrong.Add($"{t.Name}: Placed.Is says no");
                }
                Check($"rund mark, {when}: every placed {kind} thing carries our asset id", mark != null && of.Count > 0 && wrong.Count == 0,
                    $"{of.Count} things, mark '{mark}': {string.Join(", ", wrong.ToArray())}");
            }
        }

        /// <summary>What the money bag's way to money and to the chicken's pet goes by: none of it is on ours.</summary>
        private void RundBagEmpty(string when, IList<RundPlacedThing> things)
        {
            var bag = things.FirstOrDefault(t => t.Key == RundMoneyBag);
            var o = bag == null ? null : RundLive(bag.Id);
            var found = new List<string>();
            foreach (var name in new[] { "MoneyBag", "MoneyFood", "Food" })
            {
                var type = typeof(DynamicObject).Assembly.GetType(name);
                if (type == null) { found.Add("no game type " + name); continue; }
                if (o != null && ModInterop.Components(o.GameObject, type, true).Count > 0) found.Add(name);
            }
            Check($"rund mark, {when}: the placed money bag is no money and no chicken's food", o != null && found.Count == 0,
                o == null ? "no money bag" : string.Join(", ", found.ToArray()));
        }

        /// <summary>
        /// Our check in front of the four methods: patched on, a placed thing's collider is refused, the game's own counts.
        /// The methods themselves are never called.
        /// </summary>
        private void RundFourChecks(IList<RundPlacedThing> things, GameObject games)
        {
            var type = RundPlacedType;
            var refuse = type?.GetMethod("Refuse", RundAll, null, new[] { typeof(Collider) }, null);
            Check("rund mark: MapOverlay.Placed has its check, and says it is ready", refuse != null && RundPlacedValue("Ready") as bool? == true,
                $"type {type != null}, Refuse {refuse != null}, Ready {RundPlacedValue("Ready") ?? "-"}");
            if (refuse == null) return;
            var theirs = games?.GetComponentsInChildren<Collider>(true).FirstOrDefault();
            foreach (var (className, method, key) in new[]
                {
                    ("PuzzleZiplineBombHole", "OnBombTriggerEnter", RundTnt),
                    ("SewerGiantTenticles", "OnToxicWasteTriggerEnter", RundToxic),
                    ("ButtonBlockPuzzlePiece", "OnMovingBlockEnterTrigger", RundMovingBlock),
                    ("IceCreamJobMission", "OnDeliveryTriggerEnter", RundBucket),
                })
            {
                var game = typeof(DynamicObject).Assembly.GetType(className);
                var target = game == null ? null : AccessTools.Method(game, method);
                var info = target == null ? null : Harmony.GetPatchInfo(target);
                Check($"rund mark: {className}.{method} has our check before it",
                    info != null && info.Prefixes.Any(x => x.PatchMethod.DeclaringType == type), target == null ? "no such method" : $"{info?.Prefixes.Count ?? 0} prefixes");
                var t = things.FirstOrDefault(x => x.Key == key);
                var ours = t == null ? null : RundLive(t.Id)?.GameObject.GetComponentsInChildren<Collider>(true).FirstOrDefault();
                if (ours == null || theirs == null) { Check($"rund mark: {method} is asked with a placed thing and one of the game's", false, $"placed {ours != null}, game's {theirs != null}"); continue; }
                bool mine = (bool)refuse.Invoke(null, new object[] { ours }), game2 = (bool)refuse.Invoke(null, new object[] { theirs });
                Check($"rund mark: {method} would ignore the placed {t.Name} and take the game's own", !mine && game2, $"placed goes on {mine}, game's goes on {game2}");
            }
        }

        private void RundValuesSame(string when)
        {
            var now = CatRead();
            var differ = _catValues.Where(k => !now.ContainsKey(k.Key) || now[k.Key] != k.Value).Select(k => k.Key).ToArray();
            Check($"rund mark, {when}: money, pets and the other saved values are as before", differ.Length == 0, string.Join(", ", differ));
        }

        private IEnumerator RundMark()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund mark", at);
            if (!at.Ok) yield break;
            Check("rund mark: MapOverlay.Placed is there, with a mark of 32 hex digits",
                RundPlacedValue("Mark") is string m && m.Length == 32 && m.All(Uri.IsHexDigit), $"'{RundPlacedValue("Mark") ?? "-"}'");

            // ---- one of each kind, in a row ----
            var things = new List<RundPlacedThing>();
            var keys = new[] { RundMoneyBag, RundBankCard, RundTnt, RundMovingBlock, RundToxic, RundBucket };
            for (int i = 0; i < keys.Length; i++)
                yield return RundPlaceThing(keys[i], "loose", OnGround(_field + new Vector3(-8f + 3f * i, 0f, 14f)), things);
            yield return RundPlaceThing(RundLamp, "standing", OnGround(_field + new Vector3(-4f, 0f, 18f)), things);
            yield return RundPlaceThing(RundHydrant, "standing", OnGround(_field + new Vector3(2f, 0f, 18f)), things);
            var cars = new List<RuncCar>();
            yield return RuncPut("Hatchback", OnGround(_field + new Vector3(-14f, 0f, -4f)), 0f, false, cars);
            var car = cars.Count == 1 ? cars[0] : null;
            if (car != null) things.Add(new RundPlacedThing { Name = car.Name, Kind = "vehicle", Id = car.Id, Key = car.Key });
            yield return Wait(2f);
            RundMarked("placed", things);
            RundBagEmpty("placed", things);
            RundValuesSame("placed");

            // ---- the four checks, and the mission item: ours and the game's own of the same prefab ----
            var raw = new Dictionary<string, GameObject>();
            if (CatNotOurs() == null)
                foreach (var key in new[] { RundMovingBlock, RundBankCard })
                    yield return SpawnRaw("rund mark", key, _field + new Vector3(key == RundMovingBlock ? 10f : 12f, 1f, 4f), Quaternion.identity, go => raw[key] = go);
            raw.TryGetValue(RundMovingBlock, out var block);
            raw.TryGetValue(RundBankCard, out var theirCard);
            RundFourChecks(things, block);
            var card = things.FirstOrDefault(t => t.Key == RundBankCard);
            var ourId = card == null ? null : RundLive(card.Id)?.GameObject.GetComponent<HawkNetworkBehaviour>()?.GetAssetIdRaw();
            var theirId = theirCard == null ? null : theirCard.GetComponent<HawkNetworkBehaviour>()?.GetAssetIdRaw();
            // The card reader and the missions compare this id with the one they ask for.
            Check("rund mark: the placed bank card is not the card the game asks for, the game's own is",
                ourId != null && !string.Equals(ourId, RundBankCard, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(theirId, RundBankCard, StringComparison.OrdinalIgnoreCase), $"placed '{ourId ?? "-"}', game's '{theirId ?? "-"}'");
            RundDestroyQuiet("rund mark");

            // ---- save and load ----
            var ids = things.Select(t => t.Id).ToList();
            var reloaded = new Outcome();
            yield return RundWorldAgain(reloaded);
            Check("rund mark: the world loads again", reloaded.Ok, reloaded.Detail);
            if (!reloaded.Ok) yield break;
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var loaded = new Outcome();
            yield return RundAllLive(ids, loaded);
            Check("rund mark: all of them load after a save and reload", loaded.Ok, loaded.Detail);
            RundMarked("after a save and reload", things);
            RundBagEmpty("after a save and reload", things);
            RundValuesSame("after a save and reload");
            yield return Shot("rund-mission-placed");

            // ---- a placed vehicle works as before ----
            if (car == null) { Check("rund mark: the placed car is driven", false, "no car was placed"); yield break; }
            car.Object = RuncLive(car.Id);
            if (car.Object == null) { Check("rund mark: the placed car is driven", false, "it didn't load"); yield break; }
            var pc = LocalPc();
            BuildMode.CameraOf(Player(0))?.Stop();
            var harmony = new Harmony("cwan.buildmodeselftest.runddrive");
            try
            {
                RuncPatchInputs(harmony);
                var sat = new Outcome();
                yield return RuncEnter(car.Object, RuncDriverSeat(car.Object), pc, "the placed Hatchback", sat);
                Check("rund mark: a player gets into the placed car", sat.Ok);
                if (!sat.Ok) yield break;
                var far = new List<float>();
                yield return RuncDrive(car, 10f, 15f, "rund-mission-driven", far);
                Check("rund mark: the placed car drives 10 m", far.Count == 1 && far[0] >= 10f, far.Count == 1 ? $"{far[0]:F1} m" : "not driven");
                var stopped = new Outcome();
                yield return RuncStop(car, stopped);
                yield return RuncExit(car.Object, pc, "the placed Hatchback");
                Check("rund mark: the driver gets out", !car.Object.IsInUse);
                _rundDone = true;
            }
            finally
            {
                _runcDriven = null;
                harmony.UnpatchSelf();
            }
        }
    }
}
