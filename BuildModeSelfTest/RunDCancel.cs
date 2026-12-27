// Run D, section 7: B while something stands where the thing in the hand came from. A whole house, a
// single wall and a wall being fine tuned, with a car of the game's, a car somebody drives, the player's own parked car and
// a character in the way. In the next frame all of it is whole, solid and in place; nobody stays in a wall, and a car is out
// of the walls within ten seconds.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string RundBlockedUndo = "Something is in the way there.";
        private const float RundDeepMost = 0.05f;

        private enum RundWayOf { House, Piece, Tune }

        private enum RundObstacle { GameCar, DrivenCar, OwnCar, InWallLine, OnFloor }

        private sealed class RundInWay
        {
            internal RundObstacle Kind;
            internal GameObject Car;
            internal Vector3 At;   // where the car was put: the wall's place on the decks
            internal ModWorldObject Own;
            internal string Words;
            internal bool Ready;
        }

        private static string RundWords(RundObstacle o) => o == RundObstacle.GameCar ? "a car of the game's"
            : o == RundObstacle.DrivenCar ? "a driven car" : o == RundObstacle.OwnCar ? "the player's own parked car"
            : o == RundObstacle.InWallLine ? "a character in the line of a wall" : "a character where the floor comes back";

        private static string RundShort(RundObstacle o) => o == RundObstacle.GameCar ? "gamecar" : o == RundObstacle.DrivenCar ? "driven"
            : o == RundObstacle.OwnCar ? "owncar" : o == RundObstacle.InWallLine ? "inwall" : "onfloor";

        private string RundNearest(string key, Vector3 at) => RunaRecords().Where(r => r.Key == key && r.Pos != null
                && !r.Id.StartsWith(RundSiteIds, StringComparison.Ordinal))
            .OrderBy(r => Vector3.Distance(RundPoint(r.Pos), at)).Select(r => r.Id).FirstOrDefault();

        /// <summary>Player 2 out of the way, at the decks' far corner.</summary>
        private IEnumerator RundSecondAside()
        {
            var away = RundSite0 + new Vector3(24f, 0f, -17f);
            yield return StandUp(LastJoined, away, away + Vector3.forward);
        }

        private IEnumerator RundSecond(string tag, Outcome result)
        {
            result.Ok = false;
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { Check($"{tag}: a second player joins", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            yield return RundSecondAside();
            result.Ok = true;
        }

        /// <summary>The obstacle at its place, while what was there is in the hand. <see cref="RundInWay.Ready"/> false is one FAIL.</summary>
        private IEnumerator RundPutInWay(string tag, RundInWay way, Vector3 wall, Vector3 floor)
        {
            var at = new Vector3(wall.x, DeckTop, wall.z);
            way.Words = RundWords(way.Kind);
            way.At = at;
            if (way.Kind == RundObstacle.InWallLine || way.Kind == RundObstacle.OnFloor)
            {
                var spot = way.Kind == RundObstacle.OnFloor ? new Vector3(floor.x, DeckTop, floor.z) : at;
                yield return StandUp(LastJoined, spot, spot + Vector3.forward);
                var hips = LastJoined.GetPlayerTransform().position;
                way.Ready = new Vector2(hips.x - spot.x, hips.z - spot.z).magnitude <= 0.6f;
                if (!way.Ready) Check($"{tag}: the character stands there", false, $"hips {hips:F2}, place {spot:F2}");
                yield break;
            }
            if (way.Kind == RundObstacle.OwnCar)
            {
                var got = new List<RuncCar>();
                yield return RuncPut("Hatchback", at, 0f, false, got);
                if (got.Count == 1 && got[0] != null) { way.Own = got[0].Object; way.Car = got[0].Object.GameObject; }
            }
            else
            {
                yield return DropVehicle(way.Words, Item("Hatchback").Key, at + Vector3.up * 0.05f, (made, from) => way.Car = made);
                if (way.Car != null) yield return Wait(2f);
            }
            if (way.Car == null) { Check($"{tag}: {way.Words} is there", false, "none was made"); yield break; }
            if (way.Kind == RundObstacle.DrivenCar)
            {
                var seat = way.Car.GetComponent<PlayerVehicle>()?.GetActionEnterExitInteract();
                var two = Net.LocalPlayers.OrderBy(x => x.LocalIndex).Skip(1).FirstOrDefault();
                if (seat == null || two == null) { Check($"{tag}: the car has a seat and there is a second player", false); yield break; }
                seat.RequestEnter(LastJoined);
                yield return RunaWait(() => two.IsSeated == true, 6f, "player 2 in the car");
                yield return Wait(1f);
                RuncSafe("getting into " + way.Words);
                if (two.IsSeated != true) { Check($"{tag}: player 2 drives it", false, "not seated"); yield break; }
            }
            float far = new Vector2(Box(way.Car).center.x - at.x, Box(way.Car).center.z - at.z).magnitude;
            way.Ready = far <= 1.5f;
            if (!way.Ready) Check($"{tag}: {way.Words} stands through the wall", false, $"{far:F2} m from it");
        }

        private IEnumerator RundTakeAway(RundInWay way)
        {
            foreach (var pc in LocalPcs()) pc.GetPlayerControllerInteractor().ForceRequestExit();
            yield return Wait(1f);
            if (way.Own != null && way.Own.IsValid) Overlay.Delete(way.Own);
            RundDestroyQuiet("sea");
            yield return Wait(1f);
            if (LastJoined != null) yield return RundSecondAside();
        }

        /// <summary>B, then the next frame after the one in which it took.</summary>
        private IEnumerator RundPressBack(ModPlayer p, Func<bool> done, Outcome result)
        {
            result.Ok = false;
            yield return Frames(3);
            KitProbe.FlyPress(p, ModFlyButton.Back);
            for (int i = 0; i < 30 && !done(); i++) yield return null;
            result.Ok = done();
            yield return null;
        }

        /// <summary>Every member there, not held, solid and where it was, and the records unchanged.</summary>
        private void RundWholeNow(string tag, IList<string> ids, IList<RundPose> was, Dictionary<string, string> lines)
        {
            var held = ids.Where(i => RundLive(i) is ModWorldObject o && o.IsHeld).ToList();
            var gone = ids.Where(i => RundLive(i) == null).ToList();
            var hollow = ids.Where(i => RundLive(i) is ModWorldObject o && !Solid(o)).ToList();
            Check($"{tag}: in the next frame all {ids.Count} are there, none held, all solid", held.Count == 0 && gone.Count == 0 && hollow.Count == 0,
                $"{held.Count} held, {gone.Count} gone, {hollow.Count} without collision: {string.Join(", ", held.Concat(gone).Concat(hollow).Distinct().Take(8).ToArray())}");
            RundCompare($"{tag}: and in place", was);
            Check($"{tag}: the records are the same", RundRecordedAs(lines, out var said), said);
        }

        private IEnumerator RundCharacters(string tag, IList<string> parts)
        {
            foreach (var pc in LocalPcs())
            {
                var chr = pc.GetPlayerCharacter();
                if (chr == null) { Check($"{tag}: every player has a character", false); continue; }
                float deep = RundSunk(chr.gameObject, parts, out int blind);
                Check($"{tag}: after 3 s a character is alive and in no part", !chr.IsDead() && deep <= RundDeepMost && blind == 0,
                    $"dead {chr.IsDead()}, {deep:F3} m deep, {blind} pairs not measurable, hips {pc.GetPlayerTransform().position:F2}");
            }
            yield break;
        }

        private const float RundShotOut = 5f;

        /// <summary>
        /// The car's place, top speed, depth and health at 0, 1, 3 and 10 s after B: out of the walls at 1 s and from then
        /// on, never faster than 5 m/s, and at the end on the decks, at most 20 m from its place.
        /// </summary>
        private IEnumerator RundCarWatch(string tag, RundInWay way, IList<string> parts)
        {
            float t0 = Time.realtimeSinceStartup, top = 0f;
            foreach (float when in new[] { 0f, 1f, 3f, 10f })
            {
                while (Time.realtimeSinceStartup - t0 < when && way.Car != null)
                {
                    var moving = way.Car.GetComponent<Rigidbody>();
                    if (moving != null) top = Mathf.Max(top, moving.velocity.magnitude);
                    yield return null;
                }
                if (way.Car == null) break;
                float deep = RundSunk(way.Car, parts, out int blind);
                var health = way.Car.GetComponentInChildren<PlayerVehicleDestructable>(true);
                Info($"[rund] {tag}, {when:F0} s: the car at {way.Car.transform.position:F2}, top speed so far {top:F2} m/s, {deep:F3} m deep, "
                    + $"{blind} pairs not measurable, health {(health == null ? "-" : health.GetHealth().ToString())}");
                if (when >= 1f)
                    Check($"{tag}: the car is out of the walls at {when:F0} s", deep <= RundDeepMost && blind == 0, $"{deep:F3} m deep, {blind} pairs not measurable");
                if (when == 3f) yield return RundCharacters(tag, parts);
            }
            if (way.Car == null) Check($"{tag}: the car is still there after 10 s", false, "it is gone");
            else
            {
                var at = way.Car.transform.position;
                float far = new Vector2(at.x - way.At.x, at.z - way.At.z).magnitude;
                Check($"{tag}: the car was never shot out (at most {RundShotOut:F0} m/s)", top <= RundShotOut, $"{top:F2} m/s");
                Check($"{tag}: at 10 s the car stands on the decks, at most 20 m from its place", at.y >= 7.5f && at.y <= 9f && far <= 20f, $"at {at:F2}, {far:F1} m off");
            }
            if (way.Kind == RundObstacle.DrivenCar)
            {
                var two = Net.LocalPlayers.OrderBy(x => x.LocalIndex).Skip(1).FirstOrDefault();
                float off = way.Car == null || LastJoined == null ? -1f : Vector3.Distance(LastJoined.GetPlayerTransform().position, way.Car.transform.position);
                Check($"{tag}: the driver is still seated, at the car", two != null && two.IsSeated == true && off >= 0f && off <= 5f, $"{off:F1} m from it");
            }
        }

        private IEnumerator RundAfterB(string tag, RundInWay way, IList<string> parts)
        {
            if (way.Car != null) yield return RundCarWatch(tag, way, parts);
            else
            {
                yield return Wait(3f);
                yield return RundCharacters(tag, parts);
            }
        }

        /// <summary>
        /// The cars and loose things of a house just taken in the hand: where each was at that moment, which may not be where
        /// it was when the poses were noted.
        /// </summary>
        private static void RundFromHold(ModPlayer p, IList<RundPose> was)
        {
            var move = BuildMode.SessionOf(p)?.Building.Move;
            if (move == null) return;
            foreach (var pose in was.Where(x => x.Car || x.Loose))
                if (move.Members.FirstOrDefault(m => m.Id == pose.Id) is var member && member != null) pose.Live = member.From;
        }

        // ------------------------------------------------------------------ the house

        private IEnumerator RundCancelHouse()
        {
            const string tag = "rund 7, B with a house";
            var at = new Outcome();
            yield return RundOpenGround(tag, at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var second = new Outcome();
            yield return RundSecond(tag, second);
            if (!second.Ok) yield break;
            var house = new RundHouseMade();
            yield return RundHouse(p, tag, house);
            if (!house.Whole) yield break;
            var ids = house.Ids;
            var parts = ids.Where(i => i.StartsWith("st-rund7-", StringComparison.Ordinal)).ToList();
            var anchorId = RundNearest("wall", house.First + new Vector3(4f, 0f, 10f));
            var wallAt = house.First + new Vector3(4f, 0f, -2f);
            var floorAt = house.First + new Vector3(4f, 0f, 4f);
            var aside = house.Centre + Vector3.right * RundWay;
            int ran = 0;
            var ballItem = Catalogue.Find(RundBeachBall);
            var ballId = ballItem == null ? null : RundNearest(ballItem.Key, house.First + new Vector3(4f, 0f, 0f));
            _rundStep = "set-up";
            var watch = StartCoroutine(RundHouseCarWatch(house.CarId));
            foreach (RundObstacle kind in Enum.GetValues(typeof(RundObstacle)))
            {
                var name = $"{tag}, {RundWords(kind)}";
                KitProbe.Window(p)?.Close();
                _rundStep = name;
                // Each case starts with a whole house, whatever the last one broke.
                if (house.CarId != null && RundLive(house.CarId) == null)
                {
                    bool back = Overlay.BackToSpot(house.CarId);
                    yield return RunaWait(() => RundLive(house.CarId) != null, 20f, "the house's car back");
                    yield return Wait(3f);
                    Info($"[rund] {name}: the house's car was gone at the start; back to its spot {back}, there now {RundLive(house.CarId) != null}");
                }
                RundBallLog(name, ballId, "before taking");
                var was = RundPoses(ids);
                var taken = new Outcome();
                yield return RundTakeBuilding(p, anchorId, house.Centre, house.High, 24, name, taken);
                Check($"{name}: the house is in the hand", taken.Ok, taken.Detail);
                if (!taken.Ok) continue;
                RundFromHold(p, was);
                RundFramesStart("in the hand, aiming");
                yield return RundAimBuilding(p, aside);
                var way = new RundInWay { Kind = kind };
                _rundStep = "placing what is in the way";
                yield return RundPutInWay(name, way, wallAt, floorAt);
                if (!way.Ready)
                {
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(2f);
                    RundFramesStop(name);
                    yield return RundTakeAway(way);
                    continue;
                }
                var lines = RunaSnapshot();
                var done = new Outcome();
                _rundStep = name + ", B";
                RundBallLog(name, ballId, "before B");
                yield return RundPressBack(p, () => BuildMode.SessionOf(p)?.Building.Move == null, done);
                RundBallLog(name, ballId, "the frame after B");
                Check($"{name}: B takes", done.Ok, $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
                if (done.Ok) RundWholeNow(name, ids, was, lines);
                RundFramesStop(name);
                _rundStep = name + ", after B";
                if (done.Ok) yield return RundAfterB(name, way, parts);
                else yield return Tap(p, ModFlyButton.Back);
                // Furniture that really stays away shows here, whatever the frame after B drew.
                if (done.Ok) RundCompare($"{name}: 10 s later, as drawn, in place", was, drawn: true);
                yield return RundView(p, wallAt + Vector3.up, house.Centre, house.High);
                yield return Shot("rund-cancel-house-" + RundShort(kind));
                if (done.Ok) ran++;
                // Once, with the car still there: the house is still one.
                if (kind == RundObstacle.GameCar) yield return RundStillOne(p, anchorId, house);
                _rundStep = name + ", taking the obstacle away";
                yield return RundTakeAway(way);
            }
            _rundStep = "undo with a car on the old place";
            if (house.CarId != null && RundLive(house.CarId) == null) { Overlay.BackToSpot(house.CarId); yield return Wait(3f); }
            yield return RundCancelUndo(p, ids, anchorId, house, wallAt, aside);
            _rundStep = "a real wreck";
            var wrecked = new Outcome();
            yield return RundRealWreck(p, ids, anchorId, house, aside, wrecked);
            StopCoroutine(watch);
            _rundDone = ran == 5 && wrecked.Ok;
        }

        private static int RundHealth(string carId)
        {
            var part = RundLive(carId)?.GameObject.GetComponentInChildren<PlayerVehicleDestructable>(true);
            return part == null ? -1 : part.GetHealth();
        }

        /// <summary>The house's car burnt on purpose, by the game's own damage, until its wreck lies there.</summary>
        private IEnumerator RundBurn(string tag, string carId, Outcome result)
        {
            result.Ok = false;
            var car = RundLive(carId);
            var part = car?.GameObject.GetComponentInChildren<PlayerVehicleDestructable>(true);
            if (part == null) { Check($"{tag}: the house's car is there to burn", false); yield break; }
            var spot = car.GameObject.transform.position;
            part.ServerDamage(100, false, true);
            yield return RunaWait(() => RuncWreckAt(spot, 12f).Count > 0, 15f, "a destroyed car", result);
            Check($"{tag}: the car burns and leaves its wreck", result.Ok, $"{RuncWreckAt(spot, 12f).Count} wrecks at {spot:F1}");
            yield return Wait(3f);
        }

        /// <summary>A burnt car of ours doesn't block the move's undo, and "Back to its spot" brings a whole one.</summary>
        private IEnumerator RundRealWreck(ModPlayer p, IList<string> ids, string anchorId, RundHouseMade house, Vector3 aside, Outcome result)
        {
            const string tag = "rund 7, a burnt car of ours";
            result.Ok = false;
            var carId = house.CarId;
            if (carId == null || RundLive(carId) == null) { Check($"{tag}: the house's car is there", false); yield break; }
            KitProbe.Window(p)?.Close();
            var before = RunaSnapshot();
            var was = RundPoses(ids);
            var spot = RundLive(carId).GameObject.transform.position;
            int whole = RundHealth(carId), steps = Overlay.UndoCount(p);
            var burnt = new Outcome();
            yield return RundBurn(tag, carId, burnt);
            if (!burnt.Ok) yield break;
            var taken = new Outcome();
            yield return RundTakeBuilding(p, anchorId, house.Centre, house.High, 24, tag, taken);
            Check($"{tag}: the house is in the hand", taken.Ok, taken.Detail);
            if (!taken.Ok) yield break;
            RundFromHold(p, was);
            yield return RundAimBuilding(p, aside);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(3f);
            bool down = BuildMode.SessionOf(p)?.Building.Move == null;
            Check($"{tag}: the house is moved away", down && Overlay.UndoCount(p) == steps + 1, $"'{RundTitle(p)}'");
            if (!down) { yield return Tap(p, ModFlyButton.Back); yield break; }
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaSame(before, RunaSnapshot()), 20f, "the undo");
            yield return RunaWait(() => RundLive(carId) != null, 20f, "the house's car");
            yield return Wait(3f);
            Check($"{tag}: undo works", RundRecordedAs(before, out var records), records);
            RundCompare($"{tag}: and all {ids.Count} stand where they did", was, spot);
            bool undone = RundHealth(carId) >= whole && whole > 0;
            Check($"{tag}: the car is whole again, and its wreck gone", undone && RuncWreckAt(spot, 12f).Count == 0,
                $"health {RundHealth(carId)} of {whole}, {RuncWreckAt(spot, 12f).Count} wrecks");
            yield return Shot("rund-cancel-house-wreck");

            // ---- the same car burnt again, and sent back to its spot ----
            yield return RundBurn(tag + ", again", carId, burnt);
            if (!burnt.Ok) yield break;
            var lines = RunaSnapshot();
            bool sent = Overlay.BackToSpot(carId);
            yield return RunaWait(() => RundHealth(carId) >= whole, 20f, "the house's car");
            yield return Wait(3f);
            var car = RundLive(carId);
            float off = car == null ? -1f : Vector3.Distance(car.GameObject.transform.position, spot);
            Check($"{tag}: 'Back to its spot' brings it back whole, at its spot, without the wreck",
                sent && off >= 0f && off <= 1.5f && RundHealth(carId) >= whole && RuncWreckAt(spot, 12f).Count == 0,
                $"sent {sent}, {off:F2} m off, health {RundHealth(carId)} of {whole}, {RuncWreckAt(spot, 12f).Count} wrecks");
            Check($"{tag}: and the records are the same", RundRecordedAs(lines, out var said), said);
            result.Ok = true;
        }

        /// <summary>Says when the house's own car goes or comes, with the step it was in and how it was moving.</summary>
        private IEnumerator RundHouseCarWatch(string id)
        {
            if (id == null) yield break;
            bool there = true;
            var at = Vector3.zero;
            float speed = 0f, most = 0f;
            while (true)
            {
                var car = RundLive(id);
                if (car != null)
                {
                    at = car.GameObject.transform.position;
                    var body = car.GameObject.GetComponent<Rigidbody>();
                    speed = body == null ? 0f : body.velocity.magnitude;
                    most = Mathf.Max(most, speed);
                }
                if (there != (car != null))
                {
                    there = car != null;
                    Info($"[rund] the house's car {(there ? "is there again" : "is gone")}, during '{_rundStep}': at {at:F2}, {speed:F2} m/s then, {most:F2} m/s at most since last there");
                    most = 0f;
                }
                yield return null;
            }
        }

        private void RundBallLog(string tag, string id, string when)
        {
            var ball = id == null ? null : RundLive(id);
            var body = ball == null ? null : ball.GameObject.GetComponent<Rigidbody>();
            Info($"[rund] {tag}, the ball {when}: " + (ball == null ? "not there"
                : $"drawn {ball.GameObject.transform.position:F2}, its body {(body == null ? "none" : body.position.ToString("F2") + ", interpolation " + body.interpolation)}, "
                    + $"{(Time.time - Time.fixedTime) * 1000f:F1} ms since the physics step, held {ball.IsHeld}, {(body == null ? 0f : body.velocity.magnitude):F2} m/s"));
        }

        private IEnumerator RundStillOne(ModPlayer p, string anchorId, RundHouseMade house)
        {
            yield return RundColourAll(p, anchorId, house.Centre, house.High);
            var asked = new Outcome();
            yield return RundDeleteQuestion(p, anchorId, house.Centre, house.High, 0, asked);
            Check("rund 7, B with a house: afterwards the delete question says all 24 parts go", asked.Ok, asked.Detail);
            KitProbe.Window(p)?.Close();
            var taken = new Outcome();
            yield return RundTakeBuilding(p, anchorId, house.Centre, house.High, 24, "rund 7, B with a house, second move", taken);
            var move = BuildMode.SessionOf(p)?.Building.Move;
            Check("rund 7, B with a house: a second move takes all 32", taken.Ok && move != null && move.Members.Count == 32,
                move == null ? taken.Detail : $"{move.Members.Count} in the hand");
            if (move != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(3f);
        }

        private IEnumerator RundCancelUndo(ModPlayer p, IList<string> ids, string anchorId, RundHouseMade house, Vector3 wallAt, Vector3 aside)
        {
            const string tag = "rund 7, undo with a car on the old place";
            KitProbe.Window(p)?.Close();
            var before = RunaSnapshot();
            var was = RundPoses(ids);
            int steps = Overlay.UndoCount(p);
            var taken = new Outcome();
            yield return RundTakeBuilding(p, anchorId, house.Centre, house.High, 24, tag, taken);
            Check($"{tag}: the house is in the hand", taken.Ok, taken.Detail);
            if (!taken.Ok) yield break;
            RundFromHold(p, was);
            yield return RundAimBuilding(p, aside);
            yield return PressHold(p, ModFlyButton.Use, 0.1f);
            yield return Wait(3f);
            bool down = BuildMode.SessionOf(p)?.Building.Move == null;
            Check($"{tag}: the house is moved away", down && Overlay.UndoCount(p) == steps + 1, $"'{RundTitle(p)}'");
            if (!down) { yield return Tap(p, ModFlyButton.Back); yield break; }
            var way = new RundInWay { Kind = RundObstacle.GameCar };
            yield return RundPutInWay(tag, way, wallAt, wallAt);
            if (!way.Ready) { yield return RundTakeAway(way); yield break; }
            var after = RunaSnapshot();
            var stands = RundPoses(ids);
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(1f);
            string said = NotifyText(LocalPc(), "Upper center") ?? "";
            yield return Wait(2f);
            Check($"{tag}: undo says '{RundBlockedUndo}'", said == RundBlockedUndo && RunaSame(after, RunaSnapshot()), $"says '{said}'; {RunaDiff(after)}");
            RundWholeNow(tag, ids, stands, after);
            yield return Shot("rund-cancel-house-undo");
            yield return RundTakeAway(way);
            yield return Tap(p, ModFlyButton.Undo);
            yield return RunaWait(() => RunaSame(before, RunaSnapshot()), 20f, "the undo");
            yield return Wait(3f);
            Check($"{tag}: with the car away the undo works", RundRecordedAs(before, out var records), records);
            RundCompare($"{tag}: and the house stands where it was", was);
        }

        // ------------------------------------------------------------------ one wall: in the hand, and being fine tuned

        private IEnumerator RundCancelPiece() => RundCancelWall(RundWayOf.Piece);

        private IEnumerator RundCancelTune() => RundCancelWall(RundWayOf.Tune);

        private IEnumerator RundCancelWall(RundWayOf mode)
        {
            string tag = mode == RundWayOf.Piece ? "rund 7, B with one wall" : "rund 7, B while fine tuning";
            var at = new Outcome();
            yield return RundOpenGround(tag, at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var second = new Outcome();
            yield return RundSecond(tag, second);
            if (!second.Ok) yield break;
            var first = RundSite0 + new Vector3(-4f, 0.5f, 0f);
            var lines = new System.Text.StringBuilder();
            RundFloorLine(lines, "st-rundc-f", first);
            RundLine(lines, "st-rundc-w", "wall", first + new Vector3(0f, 0f, -2f), 0f, 4f, 4f, 0.25f);
            yield return RundPlant(tag, lines, at);
            if (!at.Ok) yield break;
            const string id = "st-rundc-w";
            var ids = new List<string> { "st-rundc-f", id };
            var wallAt = first + new Vector3(0f, 0f, -2f);
            float high = first.y + 16f;
            int ran = 0;
            foreach (var kind in new[] { RundObstacle.GameCar, RundObstacle.DrivenCar, RundObstacle.OwnCar, RundObstacle.InWallLine })
            {
                var name = $"{tag}, {RundWords(kind)}";
                KitProbe.Window(p)?.Close();
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                var wall = RundLive(id);
                if (wall == null) { Check($"{name}: the wall is there", false); continue; }
                var was = RundPoses(ids);
                var taken = new Outcome();
                if (mode == RundWayOf.Piece)
                {
                    yield return RundView(p, Box(wall.GameObject).center, first, high);
                    yield return PickUp(LocalPc(), p, wall, taken);
                    Check($"{name}: the wall is in the hand", taken.Ok, Named(BuildMode.HeldBy(p)));
                    if (taken.Ok) yield return LookAt(p, first + new Vector3(10f, -0.5f, -2f));
                }
                else
                {
                    yield return RundChange(p, Box(wall.GameObject).center, first, high, name, taken);
                    if (taken.Ok) yield return RundTune(p, FineTune.PositionLabel, name, taken);
                    if (taken.Ok) yield return RundArrows(p, new Vector2Int(0, 1), 5);
                }
                if (!taken.Ok) continue;
                yield return Wait(1f);
                var way = new RundInWay { Kind = kind };
                yield return RundPutInWay(name, way, wallAt, first);
                if (!way.Ready)
                {
                    yield return Tap(p, ModFlyButton.Back);
                    yield return Wait(2f);
                    yield return RundTakeAway(way);
                    continue;
                }
                var records = RunaSnapshot();
                var done = new Outcome();
                Func<bool> over = () => mode == RundWayOf.Piece ? BuildMode.HeldBy(p) == null : !RundTuning(p);
                yield return RundPressBack(p, over, done);
                Check($"{name}: B takes", done.Ok, $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
                if (done.Ok)
                {
                    RundWholeNow(name, ids, was, records);
                    yield return RundAfterB(name, way, ids);
                    ran++;
                }
                else yield return Tap(p, ModFlyButton.Back);
                yield return RundView(p, wallAt + Vector3.up, first, high);
                yield return Shot($"rund-cancel-{(mode == RundWayOf.Piece ? "wall" : "tune")}-{RundShort(kind)}");
                yield return RundTakeAway(way);
            }
            var edge = new Outcome();
            if (mode == RundWayOf.Piece) yield return RundCancelEdge(p, edge);
            _rundDone = ran == 4 && (mode != RundWayOf.Piece || edge.Ok);
        }

        /// <summary>One wall 2 m from the decks' edge, a car of the game's through it, B: the car is free and still on the decks.</summary>
        private IEnumerator RundCancelEdge(ModPlayer p, Outcome result)
        {
            const string tag = "rund 7, B with one wall near the edge";
            result.Ok = false;
            KitProbe.Window(p)?.Close();
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            // The decks reach 20 m from the site's middle that way.
            var first = RundSite0 + new Vector3(0f, 0.5f, 16f);
            var wallAt = first + new Vector3(0f, 0f, 2f);
            var lines = new System.Text.StringBuilder();
            RundFloorLine(lines, "st-rundc-ef", first);
            RundLine(lines, "st-rundc-ew", "wall", wallAt, 0f, 4f, 4f, 0.25f);
            var at = new Outcome();
            yield return RundPlant(tag, lines, at);
            if (!at.Ok) yield break;
            var ids = new List<string> { "st-rundc-ef", "st-rundc-ew" };
            float high = first.y + 16f;
            var wall = RundLive("st-rundc-ew");
            if (wall == null) { Check($"{tag}: the wall is there", false); yield break; }
            var was = RundPoses(ids);
            var taken = new Outcome();
            yield return RundView(p, Box(wall.GameObject).center, first, high);
            yield return PickUp(LocalPc(), p, wall, taken);
            Check($"{tag}: the wall is in the hand", taken.Ok, Named(BuildMode.HeldBy(p)));
            if (!taken.Ok) yield break;
            yield return LookAt(p, first + new Vector3(10f, -0.5f, -2f));
            yield return Wait(1f);
            var way = new RundInWay { Kind = RundObstacle.GameCar };
            yield return RundPutInWay(tag, way, wallAt, first);
            if (way.Ready)
            {
                var records = RunaSnapshot();
                var done = new Outcome();
                yield return RundPressBack(p, () => BuildMode.HeldBy(p) == null, done);
                Check($"{tag}: B takes", done.Ok, $"'{RundTitle(p)}', {NotifyText(LocalPc(), "Upper center") ?? "nothing said"}");
                if (done.Ok)
                {
                    RundWholeNow(tag, ids, was, records);
                    yield return RundAfterB(tag, way, ids);
                    var car = way.Car == null ? (Vector3?)null : way.Car.transform.position - RundSite0;
                    result.Ok = car != null && Mathf.Abs(car.Value.x) <= 28f && Mathf.Abs(car.Value.z) <= 20f;
                    Check($"{tag}: the car is over the decks, not over the sea", result.Ok, car == null ? "gone" : $"{car.Value:F2} from the site's middle");
                }
                else yield return Tap(p, ModFlyButton.Back);
                yield return RundView(p, wallAt + Vector3.up, first, high);
                yield return Shot("rund-cancel-wall-edge");
            }
            else yield return Tap(p, ModFlyButton.Back);
            yield return RundTakeAway(way);
        }

        // ------------------------------------------------------------------ T2: the game's own chair, on land

        private IEnumerator RundFindChair(RundSite site)
        {
            var chairs = ModWorldObjects.All.Where(o => o.IsValid && !o.IsSpawned && !o.IsScenery && !o.IsStanding && !o.IsHeld
                && Overlay.NameOf(o).IndexOf("chair", StringComparison.OrdinalIgnoreCase) >= 0 && Overlay.WhyLocked(o) == null)
                .OrderBy(o => Vector3.Distance(o.Origin.Position, _field)).ToList();
            site.Detail = $"{chairs.Count} chairs of the game's loaded";
            foreach (var chair in chairs.Take(30))
            {
                yield return null;
                if (!chair.IsValid) continue;
                var home = chair.Origin.Position;
                var area = ModWorld.AreaAt(home);
                if (area == null) continue;
                for (float r = 4f; r <= 10f; r += 2f)
                    for (int a = 0; a < 12; a++)
                    {
                        var c = home + Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * r;
                        if (!RundFlat(c, -2f, 2f, -2f, 2f, out _, out float high) || ModWorld.AreaAt(c) != area) continue;
                        site.Chair = chair;
                        site.Centre = new Vector3(c.x, high, c.z);
                        site.Detail = $"{Overlay.NameOf(chair)} at {home:F1}, {Vector3.Distance(home, _field):F0} m from the open ground, floor at {c:F1}";
                        yield break;
                    }
            }
        }

        private IEnumerator RundGameChair()
        {
            const string tag = "rund 7, the game's own chair";
            var at = new Outcome();
            yield return RundOpenGround(tag, at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var site = new RundSite();
            yield return RundFindChair(site);
            if (site.Chair == null)
            {
                BuildMode.CameraOf(p)?.Stop();
                var home = new Outcome();
                yield return GoHome(home);
                if (home.Ok) yield return RundFindChair(site);
            }
            Check($"{tag}: a chair, with 4 x 4 m of level ground at most 10 m from it", site.Chair != null, site.Detail);
            if (site.Chair == null) yield break;
            var stand = OnGround(site.Centre + new Vector3(0f, 0f, -9f));
            BuildMode.CameraOf(p)?.Stop();
            var reached = new Outcome();
            yield return Travel(stand.x, stand.z, () => Ground(stand.x, stand.z), reached);
            if (reached.Ok) yield return OverField(stand, reached);
            if (!reached.Ok) { Check($"{tag}: the builder is beside the place", false, reached.Detail); yield break; }
            if (!RundFlat(site.Centre, -2f, 2f, -2f, 2f, out float lowest, out float highest)) { Check($"{tag}: level ground there", false); yield break; }
            var first = new Vector3(site.Centre.x, highest + 0.5f, site.Centre.z);
            float high = first.y + 16f;
            var lines = new System.Text.StringBuilder();
            RundFloorLine(lines, "st-rundg-f", first, 0f, RundDeep(first.y, lowest));
            RundLine(lines, "st-rundg-w0", "wall", first + new Vector3(0f, 0f, 2f), 0f, 4f, 4f, 0.25f);
            RundLine(lines, "st-rundg-w1", "wall", first + new Vector3(2f, 0f, 0f), 90f, 4f, 4f, 0.25f);
            yield return RundPlant(tag, lines, at);
            if (!at.Ok) yield break;
            var chair = site.Chair;
            if (!chair.IsValid) { Check($"{tag}: the chair is still loaded", false); yield break; }
            var noted = RundNoteGame(chair);
            float lift = chair.GameObject.transform.position.y - Bottom(chair, out _);
            var moved = new Outcome();
            chair.Hold();
            yield return RunaMove(chair, first + new Vector3(0f, lift + 0.02f, 0f), chair.GameObject.transform.rotation, p, moved);
            noted.Id = Overlay.IdFor(chair);
            Check($"{tag}: it is brought into the house", moved.Ok && noted.Id != null, $"{moved.Detail}, {Named(chair)}");
            if (!moved.Ok || noted.Id == null) yield break;
            yield return Wait(2f);
            var parts = new[] { "st-rundg-f", "st-rundg-w0", "st-rundg-w1" };
            var ids = parts.Concat(new[] { noted.Id }).ToList();
            var building = Overlay.BuildingOf(RundLive("st-rundg-w0"));
            bool whole = building != null && building.Parts.Count == 3 && building.Things.Count == 1;
            Check($"{tag}: a building of 3 parts and the chair", whole, $"{building?.Parts.Count} and {building?.Things.Count}");
            if (!whole) yield break;
            var before = RunaSnapshot();
            var was = RundPoses(ids);
            var held = new Outcome();
            yield return RundTakeBuilding(p, "st-rundg-w0", first, high, 3, tag, held);
            Check($"{tag}: the house is in the hand", held.Ok, held.Detail);
            if (!held.Ok) yield break;
            yield return RundAimBuilding(p, first + new Vector3(0f, 0f, -8f));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(3f);
            Check($"{tag}: after move and B the records are the same", RundRecordedAs(before, out var said), said);
            RundCompare($"{tag}: and everything stands where it was", was);

            var wall = RundLive("st-rundg-w0");
            var open = new Outcome();
            yield return RundChange(p, Box(wall.GameObject).center, first, high, tag, open);
            if (!open.Ok || !RundPressRow(p, "Delete whole building", tag)) yield break;
            var asked = new Outcome();
            yield return RundAnswerPrompt(new[] { "Keep it", "Building and furniture", "Only the building" }, 1, asked, "All 3 parts go.");
            yield return Wait(3f);
            Check($"{tag}: 'Building and furniture' takes the chair too", asked.Ok && ids.All(i => RundLive(i) == null) && RundGameObject(noted) == null,
                $"{asked.Detail}; {ids.Count(i => RundLive(i) != null)} still stand");
            var done = new Outcome();
            yield return RunaStep(p, true, done);
            yield return Wait(8f);
            Check($"{tag}: the first undo brings ours back, not the chair", done.Ok && parts.All(i => RundLive(i) != null) && RundGameObject(noted) == null,
                $"{done.Detail}; {parts.Count(i => RundLive(i) != null)} of 3, chair {Named(RundGameObject(noted))}");
            yield return RunaStep(p, true, done);
            yield return RunaWait(() => RundGameObject(noted) != null, 30f, "the game's chair");
            yield return Wait(3f);
            bool back = done.Ok && RundGameObject(noted) != null;
            Check($"{tag}: the second undo brings the chair", back, $"{done.Detail}; {Named(RundGameObject(noted))}");
            RundCompare($"{tag}: all four stand where they did", was);
            yield return Shot("rund-building-gamechair");
            _rundDone = back;
        }
    }
}
