// Migration test, launch 1 (the old version): a world built through Build Mode's own paths. A later version that can
// make more kinds of parts adds them here, then builds a world of its own for the versions after it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private Vector3 _migField;
        private string _migLamp;
        private readonly List<string> _migLeftOut = new List<string>();

        private void MigLeft(string what)
        {
            _migLeftOut.Add(what);
            Info($"[mig] NOT BUILT: {what}; '{NotifyText(LocalPc(), "Upper center")}'");
        }

        private IEnumerator MigCamera(ModPlayer p, Vector3 from, Vector3 aim)
        {
            var camera = BuildMode.CameraOf(p);
            if (camera == null) yield break;
            var motion = typeof(ModFlyCamera).GetField("Motion", Inner).GetValue(camera);
            motion.GetType().GetField("Position", Inner).SetValue(motion, from);
            motion.GetType().GetField("Velocity", Inner).SetValue(motion, Vector3.zero);
            yield return Frames(2);
            yield return LookAt(p, aim);
            yield return Wait(1f);
        }

        private IEnumerator MigReady(ModPlayer p)
        {
            KitProbe.Window(p)?.Close();
            if (BuildMode.HeldBy(p) != null) { yield return Tap(p, ModFlyButton.Back); yield return Wait(0.8f); }
            var flying = new Outcome();
            if (!Flying(p)) yield return Begin(p, flying);
        }

        private IEnumerator MigHold(ModPlayer p, string key, bool shape)
        {
            yield return MigReady(p);
            if (shape) BuildMode.TakeShape(p, key);
            else
            {
                var item = RunaItems().FirstOrDefault(i => i.Key == key);
                if (item != null) yield return RunaPick(p, item);
            }
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 22f, "a " + key + " in the hand");
        }

        private IEnumerator MigNew(ModPlayer p, List<string> before, List<string> made)
        {
            yield return Wait(2f);
            made.AddRange(RunaIds().Where(i => !before.Contains(i)));
        }

        /// <summary>A part put into the free slot nearest a point, as a player would: looked at, then Use.</summary>
        private IEnumerator MigSlot(string key, Vector3 want, Vector3 middle, List<string> made, string what, float most = 2f, bool shape = true, Func<Slot, bool> only = null)
        {
            var p = Player(0);
            yield return MigHold(p, key, shape);
            if (BuildMode.HeldBy(p) == null) { MigLeft($"{what}: a {key} can't be taken"); yield break; }
            var slot = RundMap().For(key).Where(s => s.Taken == null && s.Why == null && (only == null || only(s)))
                .OrderBy(s => Vector3.Distance(RundPoint(s.Pos), want)).FirstOrDefault();
            if (slot == null || Vector3.Distance(RundPoint(slot.Pos), want) > most)
            {
                MigLeft($"{what}: no free slot for {key} near {want:F1} (nearest {(slot == null ? "-" : RundPoint(slot.Pos).ToString("F1"))})");
                yield return MigReady(p);
                yield break;
            }
            var aimed = new Outcome();
            yield return AimAt(p, slot, middle, aimed);
            for (int i = 0; i < 4 && !aimed.Ok; i++)
            {
                yield return Tap(p, ModFlyButton.TurnRight);
                yield return Wait(1f);
                var held = BuildMode.HeldBy(p);
                aimed.Ok = held != null && Vector3.Distance(held.GameObject.transform.position, RundPoint(slot.Pos)) < 0.02f;
            }
            if (!aimed.Ok) Info($"[mig] {what}: the hand isn't in the slot ({aimed.Detail}); Use anyway");
            var before = RunaIds().ToList();
            var got = new List<string>();
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return MigNew(p, before, got);
            if (got.Count == 0) MigLeft($"{what}: {key} not put down");
            else
            {
                Info($"[mig] {what}: {key} at {RundPoint(RunaItem(got[0]).Pos):F2}, wanted {want:F2}");
                made.AddRange(got);
            }
            yield return MigReady(p);
        }

        /// <summary>A thing put on the ground (or a wall) where the view meets it; the next place when it's refused.</summary>
        private IEnumerator MigFree(string key, bool shape, List<string> made, string what, params Vector3[] places)
        {
            var p = Player(0);
            foreach (var at in places)
            {
                yield return MigHold(p, key, shape);
                if (BuildMode.HeldBy(p) == null) { MigLeft($"{what}: a {key} can't be taken"); yield break; }
                yield return MigCamera(p, at + new Vector3(0f, 7f, -7f), at);
                var before = RunaIds().ToList();
                var got = new List<string>();
                yield return Tap(p, ModFlyButton.Use);
                yield return MigNew(p, before, got);
                if (got.Count > 0)
                {
                    Info($"[mig] {what}: {got.Count} record(s), first at {RundPoint(RunaItem(got[0]).Pos):F2}");
                    made.AddRange(got);
                    yield return MigReady(p);
                    yield break;
                }
                Info($"[mig] {what}: refused at {at:F1}: '{NotifyText(LocalPc(), "Upper center")}'");
                yield return MigReady(p);
            }
            MigLeft($"{what}: refused at all {places.Length} places");
        }

        /// <summary>The colour window's own swatch press, so the recent colours are kept as a player's are.</summary>
        private IEnumerator MigColour(string id, int part, string colour)
        {
            var p = Player(0);
            yield return MigReady(p);
            var o = RundLive(id);
            if (o == null || Overlay.ColourParts(o) < part) { MigLeft($"colour {colour} on {RunaItem(id)?.Name}: no part {part}"); yield break; }
            ColourWindow.Open(p, o, () => { });
            yield return Wait(1f);
            var windows = (System.Collections.IDictionary)typeof(ColourWindow).GetField("Windows", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            if (!windows.Contains(p)) { MigLeft($"colour {colour} on {RunaItem(id)?.Name}: the window didn't open"); yield break; }
            var shown = windows[p];
            shown.GetType().GetField("Part", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(shown, part);
            typeof(ColourWindow).GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new[] { shown, colour });
            yield return Wait(1f);
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
            var r = RunaItem(id);
            Info($"[mig] coloured {r?.Name} part {part} {colour}: record {r?.Colour} {r?.Colour2}");
        }

        private IEnumerator MigPutAt(string id, Vector3 pos, Quaternion rot, string what)
        {
            var p = Player(0);
            yield return MigReady(p);
            var o = RundLive(id);
            var s = BuildMode.SessionOf(p);
            if (o == null || s == null) { MigLeft($"{what}: not there"); yield break; }
            BuildMode.PickUp(s, o);
            yield return RunaWait(() => s.Held != null, 10f, what + " in the hand");
            if (s.Held == null) { MigLeft($"{what}: can't be picked up"); yield break; }
            yield return Wait(0.5f);
            BuildMode.Put(s, s.Held, pos, rot);
            yield return Wait(3f);
            var r = RunaItem(id);
            Info($"[mig] {what}: record at {(r?.Pos == null ? "-" : RundPoint(r.Pos).ToString("F2"))}, wanted {pos:F2}; '{NotifyText(LocalPc(), "Upper center")}'");
            yield return MigReady(p);
        }

        private IEnumerator MigHouses()
        {
            var p = Player(0);
            var f = _migField;
            var made = new List<string>();
            // The small house, in one go: floor, walls, doorway, windows and the one-piece roof.
            var kit = new List<string>();
            var k = OnGround(f + new Vector3(-13f, 0f, 16f));
            yield return MigFree(BuildMode.HouseKey, true, kit, "the small house", k, k + Vector3.forward * 3f);

            // Two floors by two, two storeys.
            var first = new List<string>();
            var b = OnGround(f + new Vector3(6f, 0f, 16f));
            yield return MigFree("floor", true, first, "first floor tile", b);
            if (first.Count == 0) yield break;
            b = RundPoint(RunaItem(first[0]).Pos);
            var mid = b + new Vector3(2f, 0f, 2f);
            var tiles = new[] { b, b + new Vector3(4f, 0f, 0f), b + new Vector3(0f, 0f, 4f), b + new Vector3(4f, 0f, 4f) };
            for (int i = 1; i < 4; i++) yield return MigSlot("floor", tiles[i], mid, first, "floor tile " + i);
            var door = new List<string>();
            yield return MigSlot("wall.door", b + new Vector3(0f, 0f, -2f), mid, door, "front doorway");
            yield return MigSlot("wall.window", b + new Vector3(4f, 0f, -2f), mid, made, "front window");
            var west = new List<string>();
            yield return MigSlot("wall", b + new Vector3(-2f, 0f, 0f), mid, west, "west wall 1");
            yield return MigSlot("wall", b + new Vector3(-2f, 0f, 4f), mid, west, "west wall 2");
            yield return MigSlot("wall", b + new Vector3(6f, 0f, 0f), mid, west, "east wall 1");
            yield return MigSlot("wall.window", b + new Vector3(6f, 0f, 4f), mid, made, "east window");
            var back = new List<string>();
            yield return MigSlot("wall.door", b + new Vector3(0f, 0f, 6f), mid, back, "back doorway");
            yield return MigSlot("wall", b + new Vector3(4f, 0f, 6f), mid, west, "back wall");
            yield return MigSlot("stairs", b + new Vector3(4f, 0f, 0f), mid, made, "stairs", 3f);

            // Upstairs: floors over the west side, walls round them, a tiled roof with its gable.
            float up = 4f;
            var upper = new List<string>();
            yield return MigSlot("floor", b + new Vector3(0f, up, 0f), mid, upper, "upper floor 1", 1.5f);
            yield return MigSlot("floor", b + new Vector3(0f, up, 4f), mid, upper, "upper floor 2", 1.5f);
            if (upper.Count > 0) up = (float)RunaItem(upper[0]).Pos[1] - b.y;
            var walls = new List<string>();
            yield return MigSlot("wall.window", b + new Vector3(0f, up, -2f), mid, walls, "upper south window", 1.5f);
            yield return MigSlot("wall", b + new Vector3(-2f, up, 0f), mid, walls, "upper west wall 1", 1.5f);
            yield return MigSlot("wall", b + new Vector3(-2f, up, 4f), mid, walls, "upper west wall 2", 1.5f);
            yield return MigSlot("wall", b + new Vector3(0f, up, 6f), mid, walls, "upper back wall", 1.5f);
            yield return MigSlot("wall", b + new Vector3(2f, up, 4f), mid, walls, "upper inner wall", 1.5f);
            yield return MigSlot("roof.tile", b + new Vector3(0f, up + 4f, 0f), mid, made, "roof tile 1", 2.5f);
            yield return MigSlot("roof.tile", b + new Vector3(0f, up + 4f, 4f), mid, made, "roof tile 2", 2.5f);

            // Doors last: with them in first, 0.1.0 offered no place for the floor over the front one.
            // A swinging door in each doorway: two different ones.
            var doorPieces = Pieces.All.Where(s => s.Role == 'D' && Catalogue.Offered(s.Key) && ModWorldObjects.IsKnown(s.Key) && !Catalogue.Find(s.Key).Looks
                && Catalogue.Find(s.Key).Name.IndexOf("Force", StringComparison.OrdinalIgnoreCase) < 0 && s.H >= 2.8).OrderBy(s => s.W).ThenBy(s => s.Key, StringComparer.Ordinal).ToList();
            int n = 0;
            foreach (var wall in door.Concat(back).ToList())
            {
                if (n >= doorPieces.Count) break;
                var spec = doorPieces[n++];
                var name = "door " + Catalogue.Find(spec.Key).Name;
                yield return MigReady(p);
                var slot = RundMap().For(spec.Key).FirstOrDefault(x => x.Kind == SlotKind.Door && x.Wall == wall);
                if (slot == null) { MigLeft($"{name}: the doorway offers no place"); continue; }
                int had = made.Count;
                yield return PieceInto(p, spec.Key, slot, made, "mig: " + name);
                if (made.Count == had) MigLeft($"{name}: not put into its doorway");
                yield return MigReady(p);
            }

            // Under the upper floor, a ceiling lamp.
            var lamp = new List<string>();
            yield return MigHold(p, "lamp.dome", true);
            if (BuildMode.HeldBy(p) != null)
            {
                yield return MigCamera(p, b + new Vector3(0.8f, 1.2f, -0.8f), b + new Vector3(-0.3f, up - 0.25f, 0.4f));
                var before = RunaIds().ToList();
                yield return Tap(p, ModFlyButton.Use);
                yield return MigNew(p, before, lamp);
                if (lamp.Count == 0) MigLeft("the ceiling lamp");
                else Info($"[mig] ceiling lamp at {RundPoint(RunaItem(lamp[0]).Pos):F2}");
            }
            else MigLeft("the ceiling lamp: can't be taken");
            yield return MigReady(p);
            _migLamp = lamp.FirstOrDefault();

            // A wall lamp (or another hung thing) on the house's front, outside.
            var hung = Pieces.All.Where(s => s.Role == 'H' && Catalogue.Offered(s.Key) && ModWorldObjects.IsKnown(s.Key))
                .OrderByDescending(s => Catalogue.Find(s.Key).Name.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0
                    || Catalogue.Find(s.Key).Name.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0).ThenBy(s => s.W * s.H).FirstOrDefault();
            if (hung != null && west.Count > 0)
            {
                var wallAt = RundPoint(RunaItem(west[0]).Pos);
                var face = wallAt + new Vector3(-0.13f, 2.2f, 0f);
                yield return MigHold(p, hung.Key, false);
                if (BuildMode.HeldBy(p) != null)
                {
                    yield return MigCamera(p, face + new Vector3(-6f, 1f, 0f), face);
                    var before = RunaIds().ToList();
                    var got = new List<string>();
                    yield return Tap(p, ModFlyButton.Use);
                    yield return MigNew(p, before, got);
                    if (got.Count == 0) MigLeft("hung " + Catalogue.Find(hung.Key).Name);
                    else Info($"[mig] hung {Catalogue.Find(hung.Key).Name} at {RundPoint(RunaItem(got[0]).Pos):F2}, the wall at {wallAt:F2}");
                }
                yield return MigReady(p);
            }
            else MigLeft("a hung thing: none offered or no wall");

            // Around the house: steps, ramp, fence, gate, spawn point.
            // Steps and a ramp of their own are not tried here: 0.1.0 takes them on open water only. The sea set has them.
            yield return MigFree("rail", true, made, "fence", OnGround(f + new Vector3(2f, 0f, 9f)), OnGround(f + new Vector3(-3f, 0f, 9f)));
            foreach (var role in new[] { 'G', 'W' })
            {
                var piece = Pieces.All.Where(s => s.Role == role && Catalogue.Offered(s.Key) && ModWorldObjects.IsKnown(s.Key))
                    .OrderBy(s => s.W * s.H).FirstOrDefault();
                if (piece == null) { MigLeft("a game piece of role " + role); continue; }
                var x = role == 'G' ? -22f : 22f;
                yield return MigFree(piece.Key, false, made, (role == 'G' ? "gate " : "game fence ") + Catalogue.Find(piece.Key).Name,
                    OnGround(f + new Vector3(x, 0f, 6f)), OnGround(f + new Vector3(x, 0f, -2f)));
            }
            yield return MigFree("spawn", true, made, "spawn point", OnGround(f + new Vector3(-4f, 0f, 8f)), OnGround(f + new Vector3(-8f, 0f, 6f)));

            // Paint: walls of both houses, several colours and picked ones, a roof and the lamp's two colours.
            var ids = Overlay.ColourIds;
            var kitWalls = kit.Where(i => RunaItem(i)?.Key == "wall").ToList();
            if (kitWalls.Count >= 2)
            {
                yield return MigColour(kitWalls[0], 1, ids[0]);
                yield return MigColour(kitWalls[1], 1, "#b72d2d");
            }
            if (west.Count >= 2)
            {
                yield return MigColour(west[0], 1, ids[Math.Min(3, ids.Count - 1)]);
                yield return MigColour(west[1], 1, "#2d8fb7");
            }
            if (walls.Count > 0) yield return MigColour(walls[0], 1, ids[Math.Min(5, ids.Count - 1)]);
            if (first.Count > 1) yield return MigColour(first[1], 1, ids[Math.Min(7, ids.Count - 1)]);
            var roofPiece = kit.FirstOrDefault(i => RunaItem(i)?.Key == "roof");
            if (roofPiece != null) yield return MigColour(roofPiece, 1, "#3c3c78");
            if (lamp.Count > 0) { yield return MigColour(lamp[0], 1, ids[1]); yield return MigColour(lamp[0], 2, ids[2]); }
        }

        private IEnumerator MigObjects()
        {
            var p = Player(0);
            var f = _migField;
            var pool = RunaItems().Where(i => !i.Unsafe && ModWorldObjects.IsKnown(i.Key) && Pieces.Find(i.Key) == null
                    && i.Tab != "house" && i.Tab != "buttons" && i.Kind != 'P')
                .GroupBy(i => i.Name).Select(g => g.OrderBy(i => i.Key, StringComparer.Ordinal).First()).ToList();
            var picks = new List<CatalogueItem>();
            var vehicle = pool.Where(i => i.Kind == 'V').OrderBy(i => i.Size <= 0f ? 99f : i.Size).ThenBy(i => i.Key, StringComparer.Ordinal).FirstOrDefault();
            if (vehicle != null) picks.Add(vehicle);
            var tabs = new[] { "furniture", "food", "lights", "tv", "plants", "toys", "sport", "street", "decoration", "tools", "machines", "fish", "magic", "treasure", "site" };
            for (int round = 0; picks.Count < 26 && round < 4; round++)
                foreach (var tab in tabs)
                {
                    var item = pool.Where(i => i.Tab == tab && i.Kind != 'V' && i.Size > 0.25f && i.Size <= 2.2f && !picks.Contains(i))
                        .OrderBy(i => i.Key, StringComparer.Ordinal).FirstOrDefault();
                    if (item != null && picks.Count < 26) picks.Add(item);
                }
            var made = new List<(string Id, CatalogueItem Item)>();
            for (int i = 0; i < picks.Count; i++)
            {
                var at = OnGround(f + new Vector3(-15f + i % 7 * 5f, 0f, -6f - i / 7 * 5f));
                var got = new List<string>();
                yield return MigFree(picks[i].Key, false, got, $"{picks[i].Tab} {picks[i].Name}", at, OnGround(at + new Vector3(2f, 0f, 2f)));
                if (got.Count > 0) made.Add((got[0], picks[i]));
            }
            Check("mig: at least 20 kinds of object stand", made.Select(m => m.Item.Key).Distinct().Count() >= 20, $"{made.Count} of {picks.Count}");

            var loose = made.Where(m => m.Item.Kind == 'L' && RundLive(m.Id) != null).ToList();
            if (loose.Count > 3)
            {
                // Physics on.
                var o = RundLive(loose[0].Id);
                using (Overlay.Step(p, Overlay.NameOf(o) + " let loose")) Info($"[mig] physics on for {loose[0].Item.Name}: {Overlay.Loosen(o)}");
                yield return Wait(4f);
                Check("mig: one object has physics on", RunaItem(loose[0].Id)?.Physics == true, $"{RunaItem(loose[0].Id)?.Physics}");
                // Turned on all three axes, and another only about the upright.
                var t = RundLive(loose[1].Id).GameObject.transform;
                yield return MigPutAt(loose[1].Id, t.position + Vector3.up * 0.4f, Quaternion.Euler(25f, 40f, 15f), "tilted " + loose[1].Item.Name);
                t = RundLive(loose[2].Id).GameObject.transform;
                yield return MigPutAt(loose[2].Id, t.position + new Vector3(0.6f, 0f, 0.3f), Quaternion.Euler(0f, 135f, 0f), "moved and turned " + loose[2].Item.Name);
                // Looks changed.
                int coloured = 0;
                foreach (var m in made)
                {
                    var thing = RundLive(m.Id);
                    if (thing == null || Overlay.ColourParts(thing) == 0 || coloured >= 4) continue;
                    yield return MigColour(m.Id, 1, coloured % 2 == 0 ? Overlay.ColourIds[2 + coloured] : "#7fd11a");
                    coloured++;
                }
                Info($"[mig] {coloured} objects coloured");
            }

            // A button with the ceiling lamp as what it works on.
            var buttons = RunaItems().Where(i => i.Tab == "buttons" && ModWorldObjects.IsKnown(i.Key) && !i.Unsafe)
                .OrderByDescending(i => i.Name.IndexOf("Button", StringComparison.OrdinalIgnoreCase) >= 0).ThenBy(i => i.Name, StringComparer.Ordinal).ToList();
            bool linked = false;
            for (int i = 0; i < Math.Min(4, buttons.Count) && !linked; i++)
            {
                var got = new List<string>();
                var at = OnGround(f + new Vector3(-12f - i * 3f, 0f, 3f));
                yield return MigFree(buttons[i].Key, false, got, "button " + buttons[i].Name, at, OnGround(at + Vector3.left * 3f));
                if (got.Count == 0) continue;
                var kind = Overlay.KindOf(got[0]);
                if (kind == null || _migLamp == null || GameFields.Trigger(kind.Key) == null) continue;
                linked = Overlay.SetLinks(got[0], new[] { _migLamp }, p);
                Info($"[mig] {buttons[i].Name} linked to the ceiling lamp: {linked}");
            }
            Check("mig: a button works on the ceiling lamp", linked);
        }

        private IEnumerator MigSea()
        {
            var p = Player(0);
            foreach (var shore in Shores)
            {
                var way = Forward(shore.z);
                var edge = new Vector3(shore.x, 0f, shore.y);
                var pivot = JettyPivot(shore);
                var inland = edge + way * 3f;
                yield return EndCamera();
                BuildMode.CameraOf(p)?.Stop();
                var reached = new Outcome();
                yield return Travel(inland.x, inland.z, () => Ground(inland.x, inland.z), reached);
                var ground = Ground(inland.x, inland.z);
                if (!reached.Ok || ground == null) continue;
                Info($"[mig] the shore used: {edge:F0}");
                if (Vector3.Distance(edge, MigShore) > 1f) Check("mig: the shore is the dump's anchor", false, $"{edge:F0}");
                yield return StandUp(LocalPc(), ground.Value, pivot);
                var begun = new Outcome();
                yield return Begin(p, begun);
                if (!begun.Ok) yield break;
                yield return MigHold(p, BuildMode.JettyKey, true);
                yield return MigCamera(p, pivot + way * 22f + Vector3.up * 8f, pivot);
                var before = RunaIds().ToList();
                var got = new List<string>();
                yield return Tap(p, ModFlyButton.Use);
                yield return MigNew(p, before, got);
                Check("mig: the jetty is put down at the shore", got.Count == 3, $"{got.Count}; '{NotifyText(LocalPc(), "Upper center")}'");
                yield return MigReady(p);
                if (got.Count == 0) continue;
                // The platform's open side against the jetty's far end.
                var middle = new Vector3(pivot.x, DeckTop, pivot.z) - way * 16f;
                var turn = Quaternion.Euler(0f, shore.z - 90f, 0f);
                yield return MigHold(p, BuildMode.SeaKey, true);
                var s = BuildMode.SessionOf(p);
                if (s?.Held != null)
                {
                    yield return MigCamera(p, middle + new Vector3(0f, 14f, 0f) + way * 20f, middle);
                    before = RunaIds().ToList();
                    var sea = new List<string>();
                    BuildMode.Put(s, s.Held, middle, turn);
                    yield return Wait(3f);
                    yield return MigNew(p, before, sea);
                    Check("mig: the sea platform is put down", sea.Count >= 29, $"{sea.Count}; '{NotifyText(LocalPc(), "Upper center")}'");
                }
                else MigLeft("the sea platform: can't be taken");
                yield return MigReady(p);
                yield break;
            }
            Check("mig: a shore takes the jetty", false);
        }

        private IEnumerator MigIsland()
        {
            var p = Player(0);
            var reached = new Outcome();
            yield return MigGo(1, reached);
            if (!reached.Ok) yield break;
            yield return Wait(5f);
            var drawers = Drawers();
            var couch = Couch();
            Check("mig: the home's couch and drawers are there", drawers != null && couch != null);
            if (drawers == null || couch == null) yield break;
            var t = couch.GameObject.transform;
            var to = t.position + new Vector3(0f, 0f, 1f);
            var rot = Quaternion.Euler(0f, 90f, 0f) * t.rotation;
            var s = BuildMode.SessionOf(p);
            BuildMode.PickUp(s, couch);
            yield return RunaWait(() => s.Held != null, 10f, "the couch in the hand");
            if (s.Held != null)
            {
                BuildMode.Put(s, s.Held, to, rot);
                yield return Wait(3f);
            }
            Check("mig: the couch is moved", RunaRecords().Any(r => r.Kind == MapItem.WorldProp && r.Key == CouchId && !r.Deleted),
                $"'{NotifyText(LocalPc(), "Upper center")}'");
            yield return MigReady(p);
            drawers = Drawers();
            if (drawers != null) FurnitureWindow.Delete(p, drawers, null);
            yield return Wait(3f);
            Check("mig: the drawers are deleted", RunaRecords().Any(r => r.Key == DrawersId && r.Deleted), $"'{NotifyText(LocalPc(), "Upper center")}'");
            Info($"[mig] mission protection off: {Overlay.TurnProtectionOff(p) ?? "done"}, protected {Overlay.Protected}");
            yield return Wait(2f);
        }

        private IEnumerator MigBuild()
        {
            if (!Auto.Value) yield break;
            _catStop = null;
            if (!RunLocked("runmigbuild")) yield break;
            BuildMode.NoMenuAtStart = true;
            BuildMode.NoAgain = true;
            yield return Guard("mig1: start", RunaStart(true), 300f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("mig1: a world of this run", false, _catStop ?? "no store"); yield break; }
            using (var log = new LogCapture(true))
            {
                var at = new Outcome();
                yield return MigGo(0, at);
                if (!at.Ok) yield break;
                _migField = OnGround(new Vector3(Far.x, 40f, Far.y));
                _field = _migField;
                yield return SetHour(90f);
                Check("mig1: the file starts with nothing", RunaRecords().Count == 0, $"{RunaRecords().Count}");
                yield return Guard("mig1: houses", MigHouses(), 1200f);
                yield return Guard("mig1: objects", MigObjects(), 900f);
                yield return Guard("mig1: sea", MigSea(), 300f);
                yield return Guard("mig1: island", MigIsland(), 200f);
                Info($"[mig] {RunaRecords().Count} records built; left out {_migLeftOut.Count}: {string.Join(" | ", _migLeftOut.ToArray())}");
                File.WriteAllLines(Path.Combine(MigDir, "mig-leftout.txt"), _migLeftOut.ToArray());
                var again = new Outcome();
                yield return RundWorldAgain(again);
                Check("mig1: saved, left to the menu and loaded again", again.Ok, again.Detail);
                if (!again.Ok) yield break;
                yield return Guard("mig1: what works", MigWorks("old"), 600f);
                var last = new Outcome();
                yield return RundWorldAgain(last);
                Check("mig1: saved and loaded once more", last.Ok, last.Detail);
                if (!last.Ok) yield break;
                // Nothing is touched from here on: this is what the new version starts from and is held against.
                yield return Guard("mig1: baseline", MigDump("L1-baseline"), 600f);
                yield return Guard("mig1: pictures", MigViews("old"), 300f);
                var home = new Outcome();
                yield return MigGo(0, home);
                MigFiles("L1-end");
                RundErrors("mig1", log);
            }
            Info("[mig] launch 1 reached its end");
        }
    }
}
