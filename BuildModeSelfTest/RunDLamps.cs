// Run D, the ceiling lamps: a house of planted parts at midnight, one
// lamp of each kind with no, the usual and a strong ceiling light, the shade colours, ten lamps in a hall and what one light
// costs, and the interact key, a reload and a way off and back. Pictures are rund-lamp-*, to be judged by eye; what a number can say is
// checked here. The ceilings' part is in RunDCeiling.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const int RundLampsNumber = 14;
        private const float LampNight = 270f, LampDay = 90f;

        // The lamp room: the storey above the ground floor, over the house's first tile; its ceiling is the next floor.
        private const float LampRoom = 4.25f, LampCeiling = 8.25f, LampTop = 8.5f;

        private static void LampLine(StringBuilder to, string id, string key, Vector3 pos)
        {
            var size = Shapes.Find(key).Sizes[0];
            if (to.Length > 0) to.Append(',');
            to.Append("{\"id\":\"").Append(id).Append("\",\"kind\":\"shape\",\"key\":\"").Append(key).Append("\",\"name\":\"").Append(key)
                .Append("\",\"pos\":[").Append(Numbers(pos.x, pos.y, pos.z)).Append("],\"rot\":[0,0,0,1],\"size\":[").Append(Numbers(size[0], size[1], size[2])).Append("]}");
        }

        // Three storeys on two by two tiles, with the room of one tile in the middle storey.
        private static StringBuilder LampHouse(RundFrame h)
        {
            var to = new StringBuilder();
            for (int i = 0; i < 4; i++) RundFloorLine(to, "lamp-ground" + i, h.At(4f * (i % 2), -4f * (i / 2)));
            foreach (float up in new[] { 0f, LampRoom })
                for (int i = 0; i < 2; i++)
                {
                    float along = 4f * i;
                    RundLine(to, $"lamp-front{up}-{i}", i == 0 ? "wall.door" : "wall", h.At(along, 2f, up), 0f, 4f, 4f, 0.25f);
                    RundLine(to, $"lamp-back{up}-{i}", "wall", h.At(along, -6f, up), 180f, 4f, 4f, 0.25f);
                    RundLine(to, $"lamp-left{up}-{i}", "wall", h.At(-2f, -along, up), 270f, 4f, 4f, 0.25f);
                    RundLine(to, $"lamp-right{up}-{i}", "wall", h.At(6f, -along, up), 90f, 4f, 4f, 0.25f);
                }
            RundLine(to, "lamp-inner-back", "wall", h.At(0f, -2f, LampRoom), 0f, 4f, 4f, 0.25f);
            RundLine(to, "lamp-inner-right", "wall", h.At(2f, 0f, LampRoom), 90f, 4f, 4f, 0.25f);
            RundLine(to, "lamp-floor1", "floor", h.At(2f, -2f, LampRoom), 0f, 8f, 0.25f, 8f);
            RundLine(to, "lamp-floor2", "floor", h.At(2f, -2f, LampTop), 0f, 8f, 0.25f, 8f);
            // Upstairs, over the lamp's room: light coming from below would show on it, which no floor can.
            RundLine(to, "lamp-top-wall", "wall", h.At(0f, -2f, LampTop), 0f, 4f, 4f, 0.25f);
            return to;
        }

        // Eight by sixteen metres beside the house, with ten lamps under its ceiling.
        private static StringBuilder LampHall(RundFrame h, List<string> ids)
        {
            var to = new StringBuilder();
            for (int i = 0; i < 8; i++) RundFloorLine(to, "lamp-hall" + i, h.At(12f + 4f * (i % 2), -4f * (i / 2)));
            for (int i = 0; i < 4; i++)
            {
                RundLine(to, "lamp-hall-left" + i, "wall", h.At(10f, -4f * i), 270f, 4f, 4f, 0.25f);
                RundLine(to, "lamp-hall-right" + i, "wall", h.At(18f, -4f * i), 90f, 4f, 4f, 0.25f);
            }
            for (int i = 0; i < 2; i++)
            {
                RundLine(to, "lamp-hall-front" + i, i == 0 ? "wall.door" : "wall", h.At(12f + 4f * i, 2f), 0f, 4f, 4f, 0.25f);
                RundLine(to, "lamp-hall-back" + i, "wall", h.At(12f + 4f * i, -14f), 180f, 4f, 4f, 0.25f);
            }
            RundLine(to, "lamp-hall-roof", "floor", h.At(14f, -6f, 4.25f), 0f, 8f, 0.25f, 16f);
            ids.Clear();
            for (int i = 0; i < 10; i++)
            {
                ids.Add("lamp-ten" + i);
                LampLine(to, ids[i], Shapes.LampDome, h.At(12.5f + 3f * (i % 2), -3f * (i / 2), 4f));
            }
            return to;
        }

        private static Light LampLight(string id)
        {
            var o = Overlay.BuiltShape(id);
            var at = o != null && o.IsValid ? o.GameObject.transform.Find("light") : null;
            return at == null ? null : at.GetComponent<Light>();
        }

        // The toolkit's fly camera put there. Build Mode flies with one of its own, which has to go first: two can't fly one
        // player. A camera that isn't there is a FAIL, else the picture would be of some other place.
        private IEnumerator LampLook(string what, Vector3 from, Vector3 at, float settle = 1f)
        {
            var flying = BuildMode.CameraOf(Player(0));
            if (flying != null)
            {
                flying.Stop();
                yield return Wait(0.5f);
            }
            yield return Look("rund lamps", from, at, settle);
            var eye = LocalPc().GetGameplayCamera().GetCamera().transform;
            bool there = _probeCamera != null && _probeCamera.Active && Vector3.Distance(eye.position, from) < 0.5f && Vector3.Angle(eye.forward, at - from) < 10f;
            if (!there) Check($"rund lamps: the camera is in its place for {what}", false,
                $"{Vector3.Distance(eye.position, from):F1} m and {Vector3.Angle(eye.forward, at - from):F0} degrees off, flying {_probeCamera != null && _probeCamera.Active}");
        }

        private IEnumerator LampPicture(string name, Vector3 from, Vector3 at)
        {
            yield return LampLook(name, from, at);
            yield return Shot("rund-lamp-" + name);
        }

        // A picture from in the room: the camera inside its walls, and the lamp on the screen.
        private IEnumerator LampInRoom(RundFrame h, string name, Vector3 from)
        {
            var lamp = h.At(0f, 0f, LampCeiling - 0.3f);
            yield return LampLook(name, from, h.At(0f, 0f, LampRoom + 2.9f));
            var camera = LocalPc().GetGameplayCamera().GetCamera();
            var local = camera.transform.position - h.P;
            var seen = camera.WorldToViewportPoint(lamp);
            Check($"rund lamps: {name} is taken from inside the room, looking at the lamp",
                Mathf.Abs(local.x) < 2f && Mathf.Abs(local.z) < 2f && local.y > LampRoom && local.y < LampCeiling
                    && seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f,
                $"at {local.x:F1}, {local.y:F1}, {local.z:F1} of the house, the lamp at {seen.x:F2}, {seen.y:F2} of the screen");
            yield return Shot("rund-lamp-" + name);
        }

        // The mean brightness of the middle of the screen, 0 to 255: what the camera looks at.
        private IEnumerator LampLuma(Vector3 from, Vector3 at, float[] into)
        {
            yield return LampLook("a brightness", from, at);
            yield return new WaitForEndOfFrame();
            int w = Screen.width / 5, h = Screen.height / 5;
            var picture = new Texture2D(w, h, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(2 * w, 2 * h, w, h), 0, 0);
            var pixels = picture.GetPixels32();
            double sum = 0;
            for (int i = 0; i < pixels.Length; i++) sum += 0.299 * pixels[i].r + 0.587 * pixels[i].g + 0.114 * pixels[i].b;
            UnityEngine.Object.Destroy(picture);
            into[0] = (float)(sum / Math.Max(1, pixels.Length));
        }

        // On against off from one place: the difference in brightness.
        private IEnumerator LampAdds(string id, Vector3 from, Vector3 at, float[] adds)
        {
            var on = new float[1];
            var off = new float[1];
            yield return LampLuma(from, at, on);
            Switches.Set(id, false, false);
            yield return Wait(1f);
            yield return LampLuma(from, at, off);
            Switches.Set(id, true, false);
            yield return Wait(1f);
            adds[0] = on[0] - off[0];
        }

        // How long a frame takes, in ms: the middle one of so many.
        private static IEnumerator LampMedian(int frames, float[] into)
        {
            var ms = new List<float>(frames);
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                ms.Add(Time.unscaledDeltaTime * 1000f);
            }
            ms.Sort();
            into[0] = ms[ms.Count / 2];
        }

        // What one light costs: 24 copies of it in one place, too weak to see, switched off and on close together, so that
        // what drifts slowly (the clock, loading) is in both. The game gives no graphics time, so it's the frame's, without
        // vsync and cap.
        private IEnumerator LampCost(string what, string child)
        {
            const int Copies = 24, Rounds = 12;
            var lamp = Overlay.BuiltShape("lamp-ten0");
            var at = lamp == null ? null : lamp.GameObject.transform.Find(child);
            var source = at == null ? null : at.GetComponent<Light>();
            if (source == null) { Check($"rund lamps: there is a {what} to measure", false); yield break; }
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var copies = new List<Light>();
            var each = new List<float>();
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                for (int i = 0; i < Copies; i++)
                {
                    var go = UnityEngine.Object.Instantiate(source.gameObject);
                    go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                    var light = go.GetComponent<Light>();
                    light.intensity = 0.02f;
                    light.enabled = false;
                    copies.Add(light);
                }
                yield return Wait(2f);
                var median = new float[1];
                for (int round = 0; round < Rounds; round++)
                {
                    // The game lowers its resolution when the graphics are late, which hides what something costs.
                    float scale = ScalableBufferManager.widthScaleFactor, on = 0f, off = 0f;
                    bool changed = false;
                    foreach (bool lit in new[] { false, true, true, false })
                    {
                        foreach (var light in copies) light.enabled = lit;
                        for (int i = 0; i < 15; i++) yield return null;
                        yield return LampMedian(60, median);
                        if (lit) on += median[0] / 2f;
                        else off += median[0] / 2f;
                        changed |= ScalableBufferManager.widthScaleFactor != scale;
                    }
                    Info($"[rund] lamps time: {what}, round {round}: off {off:F2} ms, on {on:F2} ms, resolution {scale:F2}{(changed ? ", changed: dropped" : "")}");
                    if (!changed) each.Add((on - off) / Copies);
                }
            }
            finally
            {
                foreach (var light in copies)
                    if (light != null) UnityEngine.Object.Destroy(light.gameObject);
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
            }
            each.Sort();
            if (each.Count < 4) { Info($"[rund] lamps time: one {what}: can't tell, {each.Count} rounds left"); yield break; }
            float middle = each[each.Count / 2], low = each[each.Count / 4], high = each[each.Count * 3 / 4];
            bool told = high - low <= Math.Abs(middle) / 2f;
            Info($"[rund] lamps time: one {what}: {(told ? $"{middle:F3} ms" : "can't tell")} (quarters {low:F3} to {high:F3} ms, middle {middle:F3}, {each.Count} rounds)");
        }

        // The variants of the ceiling light: none, the usual one, a strong one.
        private static readonly (string Name, float Share)[] LampShares = { ("a", 0f), ("b", 1.25f), ("c", 2f) };

        private IEnumerator RundLampsSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("rund lamps", at);
            if (!at.Ok) yield break;
            var h = RundRowFrame(20, -16);
            if (h == null) yield break;
            // The copy has the player's brightness, and a brightened screen misleads whoever judges.
            foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
            {
                Info($"[rund] lamps: brightness {lut.Brightness} and contrast {lut.Contrast} on {lut.gameObject.name}, set to 0");
                lut.Brightness = 0f;
                lut.Contrast = 0f;
            }
            yield return SetHour(LampNight);
            float share = LampRules.FillShare;
            try
            {
                if (RunDWords.OnlyHall(Words))
                {
                    yield return Guard("rund lamps: ten in a hall", LampTen(h), 300f);
                }
                else
                {
                    yield return Guard("rund lamps: one of each kind", LampKinds(h), 400f);
                    yield return Guard("rund lamps: spot against point, and the colours", LampColours(h), 150f);
                    yield return Guard("rund lamps: ten in a hall", LampTen(h), 300f);
                    yield return Guard("rund lamps: the interact key and what stays off", LampSwitched(h), 250f);
                    yield return Guard("rund lamps: under ceilings", LampCeilings(h), 400f);
                }
            }
            finally { Lamps.Override = -1; LampRules.FillShare = share; }
            yield return SetHour(LampDay);
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator LampKinds(RundFrame h)
        {
            bool first = true;
            float usual = LampRules.FillShare;
            foreach (var key in new[] { Shapes.LampDome, Shapes.LampRound, Shapes.LampLong })
            {
                string id = "lamp-one", name = key.Substring("lamp.".Length);
                var records = LampHouse(h);
                LampLine(records, id, key, h.At(0f, 0f, LampCeiling));
                var ready = new Outcome();
                yield return RundPlant("rund lamps, " + name, records, ready);
                if (!ready.Ok) yield break;
                var door = h.At(0f, 1.7f, LampRoom + 1.6f);
                var floor = h.At(0f, -0.4f, LampRoom);
                var adds = new float[1];
                foreach (var (variant, share) in LampShares)
                {
                    LampRules.FillShare = share;
                    string what = $"{name}-{variant}";
                    yield return LampLook(what + ", the floor", door, floor, 2f);
                    if (first)
                    {
                        var main = Camera.main;
                        Info($"[rund] lamps: graphics tier {Graphics.activeTier}, rendering path {(main == null ? "-" : main.actualRenderingPath.ToString())}, "
                            + $"quality {QualitySettings.GetQualityLevel()}, pixel lights {QualitySettings.pixelLightCount}");
                        Check("rund lamps: a material to glow with is there", ShapeBuilder.GlowReady());
                    }
                    first = false;
                    var light = LampLight(id);
                    Check($"rund lamps: the {what} lamp's light is on", light != null && light.enabled, light == null ? "no light" : $"{light.type}, {light.intensity:F2}");
                    yield return LampInRoom(h, what + "-door", door);
                    yield return LampAdds(id, door, h.At(0f, -1.875f, LampRoom + 3f), adds);
                    Check($"rund lamps: the {what} lamp lights the wall 3 m up", adds[0] > 10f, $"{adds[0]:F1} of 255 more than off");
                    if (share != usual) continue;
                    yield return LampAdds(id, door, floor, adds);
                    Check($"rund lamps: the {what} lamp lights the floor under it", adds[0] > 5f, $"{adds[0]:F1} of 255 more than off");
                    yield return LampAdds(id, h.At(0.8f, 1.7f, LampRoom + 1.6f), h.At(0.8f, 0f, LampCeiling), adds);
                    Check($"rund lamps: the {what} lamp lights the ceiling beside it", adds[0] > 15f, $"{adds[0]:F1} of 255 more than off");
                    yield return LampPicture(name + "-outside", h.At(-12f, 14f, 9f), h.At(1f, -1f, 5f));
                    var above = h.At(1.7f, 1.7f, LampTop + 2.5f);
                    var top = h.At(-0.5f, -0.5f, LampTop);
                    yield return LampPicture(name + "-above", above, top);
                    yield return LampAdds(id, above, top, adds);
                    Check($"rund lamps: the storey above the {what} lamp is no brighter for it", adds[0] < 3f, $"{adds[0]:F1} of 255");
                    yield return LampAdds(id, h.At(0f, 1.5f, LampTop + 0.6f), h.At(0f, -1.875f, LampTop + 0.5f), adds);
                    Check($"rund lamps: a wall upstairs is no brighter for the {what} lamp", adds[0] < 3f, $"{adds[0]:F1} of 255");
                    yield return LampPicture(name + "-below", h.At(1.7f, 1.7f, 2.5f), h.At(-0.5f, -0.5f, 0.2f));
                }
                LampRules.FillShare = usual;
            }
        }

        private IEnumerator LampColours(RundFrame h)
        {
            var records = LampHouse(h);
            LampLine(records, "lamp-one", Shapes.LampDome, h.At(0f, 0f, LampCeiling));
            var ready = new Outcome();
            yield return RundPlant("rund lamps, colours", records, ready);
            if (!ready.Ok) yield break;
            var door = h.At(0f, 1.7f, LampRoom + 1.6f);
            var o = Overlay.BuiltShape("lamp-one");
            foreach (var colour in new[] { "yellow", "blue", "red", "black" })
            {
                Check($"rund lamps: the shade takes {colour}", o != null && Overlay.SetColour(o, 1, colour));
                yield return Wait(0.5f);
                yield return LampInRoom(h, "shade-" + colour, door);
            }
            Switches.Set("lamp-one", false, false);
            yield return Wait(1f);
            Check("rund lamps: switched off it gives no light", Lamps.LitCount == 0, $"{Lamps.LitCount} lit");
            yield return LampInRoom(h, "off", door);
            Switches.Set("lamp-one", true, false);
            Lamps.Override = 0;
            yield return Wait(1f);
            yield return LampInRoom(h, "glow-without-light", door);
            Lamps.Override = -1;
        }

        private IEnumerator LampTen(RundFrame h)
        {
            var ids = new List<string>();
            var records = LampHall(h, ids);
            var ready = new Outcome();
            yield return RundPlant("rund lamps, ten in a hall", records, ready);
            if (!ready.Ok) yield break;
            yield return LampLook("the hall", h.At(14f, 1.6f, 2.2f), h.At(14f, -8f, 1f));
            Lamps.Override = 10;
            yield return Wait(5f);
            float usual = LampRules.FillShare;
            foreach (var (variant, share) in LampShares)
            {
                LampRules.FillShare = share;
                yield return Wait(1f);
                yield return Shot("rund-lamp-hall-" + variant);
            }
            LampRules.FillShare = usual;
            foreach (int lit in new[] { 0, 1, 4, 10 })
            {
                Lamps.Override = lit;
                yield return Wait(1.5f);
                Check($"rund lamps: at a limit of {lit}, {lit} are lit", Lamps.LitCount == lit, $"{Lamps.LitCount}");
            }
            yield return LampCost("main light", "light");
            yield return LampCost("ceiling light", "fill");
            Lamps.Override = -1;
            yield return Wait(1f);
            int limit = LampRules.Limit(1, QualitySettings.GetQualityLevel());
            Check("rund lamps: no more lit than the limit", Lamps.LitCount <= limit, $"{Lamps.LitCount} of at most {limit}");
            var seen = new List<string>();
            for (int i = 0; i <= 12; i++)
            {
                yield return LampLook("the walk", h.At(14f, 1f - i, 2.2f), h.At(14f, -13f, 1.2f), 0.5f);
                seen.Add(Lamps.LitCount.ToString());
                if (i % 4 == 0) yield return Shot("rund-lamp-walk-" + i);
            }
            Info("[rund] lamps: lit while walking the hall: " + string.Join(" ", seen.ToArray()));

            yield return EndCamera();
            var players = new List<ModPlayer>();
            // On the hall's floor, not on its roof.
            yield return RunbPlayers(2, h.At(14f, -2f, 0.1f), players, h.P.y);
            Check("rund lamps: two players for the split screen", players.Count == 2, $"{players.Count}");
            if (players.Count < 2) yield break;
            yield return Wait(2f);
            limit = 2 * LampRules.Limit(2, QualitySettings.GetQualityLevel());
            Check("rund lamps: in split screen some are lit, no more than both limits", Lamps.LitCount > 0 && Lamps.LitCount <= limit, $"{Lamps.LitCount} of at most {limit}");
            yield return Shot("rund-lamp-split");
            foreach (var id in ids) Switches.Set(id, false, false);
            yield return Wait(2f);
            foreach (var id in ids) Switches.Set(id, true, false);
        }

        // The interactor's own way for the key: what it has near, through its RequestEnter.
        private static string LampPress()
        {
            var it = LocalPc().GetPlayerControllerInteractor();
            try
            {
                var type = it.GetType();
                var property = AccessTools.Property(type, "nearbyAction");
                object near = property != null ? property.GetValue(it, null) : AccessTools.Field(type, "nearbyAction")?.GetValue(it);
                var enter = AccessTools.Method(type, "RequestEnter");
                if (near == null || enter == null) return near == null ? "the game has nothing near" : "no RequestEnter";
                enter.Invoke(it, new[] { near });
                return null;
            }
            catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
        }

        private IEnumerator LampSwitched(RundFrame h)
        {
            const string Id = "lamp-one";
            var records = LampHouse(h);
            LampLine(records, Id, Shapes.LampDome, h.At(0f, 0f, LampCeiling));
            var ready = new Outcome();
            yield return RundPlant("rund lamps, the key", records, ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            yield return EndCamera();
            BuildMode.CameraOf(p)?.Stop();
            yield return StandUp(LocalPc(), h.At(0.2f, 0.2f, LampRoom + 0.1f), h.At(0f, -2f, LampRoom + 0.1f));
            var reaches = (IDictionary)typeof(Overlay).GetField("Reaches", RunaStatic).GetValue(null);
            var o = Overlay.BuiltShape(Id);
            var reach = o != null && reaches.Contains(o) ? (ModInteractable)reaches[o] : null;
            var offered = new Outcome();
            if (reach != null) yield return RunaWait(() => reach.IsTargetedBy(p), 8f, "the lamp offered to the key", offered);
            Check("rund lamps: standing under the lamp, the key would use it", reach != null && offered.Ok,
                reach == null ? "no interactable" : $"{reach}; the player is at {LocalPc().GetPlayerTransform().position.y - h.P.y - LampRoom:F2} m over the floor");
            if (reach != null && offered.Ok)
            {
                yield return Shot("rund-lamp-prompt");
                string failed = LampPress();
                yield return Wait(1f);
                Check("rund lamps: the key switches it off", failed == null && !Switches.IsOn(Id), failed ?? $"on {Switches.IsOn(Id)}");
                yield return Shot("rund-lamp-switched-off");
            }
            if (Switches.IsOn(Id)) Switches.Set(Id, false, true);   // the rest is checked either way

            var reloaded = new Outcome();
            yield return RundWorldAgain(reloaded);
            Check("rund lamps: the world loads again", reloaded.Ok, reloaded.Detail);
            if (!reloaded.Ok) yield break;
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => Overlay.BuiltShape(Id) != null, 60f, "the lamp");
            yield return Wait(1f);
            Check("rund lamps: off after a save and reload", Overlay.BuiltShape(Id) != null && !Switches.IsOn(Id) && Lamps.LitCount == 0,
                $"built {Overlay.BuiltShape(Id) != null}, on {Switches.IsOn(Id)}, {Lamps.LitCount} lit");

            var away = new Outcome();
            yield return Travel(_field.x + 330f, _field.z, () => Ground(_field.x + 330f, _field.z), away);
            yield return Wait(8f);
            Info($"[rund] lamps: 330 m away, the lamp is {(Overlay.BuiltShape(Id) == null ? "gone" : "still built")}");
            var back = new Outcome();
            yield return RunaField(back);
            if (!back.Ok) yield break;
            yield return RunaWait(() => Overlay.BuiltShape(Id) != null, 60f, "the lamp again");
            yield return Wait(1f);
            Check("rund lamps: 330 m away and back it is still off", Overlay.BuiltShape(Id) != null && !Switches.IsOn(Id) && Lamps.LitCount == 0,
                $"away {away.Ok}, built {Overlay.BuiltShape(Id) != null}, on {Switches.IsOn(Id)}, {Lamps.LitCount} lit");
        }
    }
}
