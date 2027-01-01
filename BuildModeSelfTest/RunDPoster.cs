// s:poster: the showcase house, half built and in many colours, pictured in Build Mode with the missing wall in hand, the
// Build window over it and Paint Mode on it. 1920 x 1080 pictures for the website. The checks only say each picture shows
// what it is for.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string PoRed = "#e85656", PoOrange = "#ee9650", PoYellow = "#f0ce54", PoGreen = "#82d65a",
            PoTurquoise = "#54d6c8", PoBlue = "#569ae8", PoPurple = "#ac68e8", PoPink = "#f678ac";

        // The camera of the first picture and the foot of the missing wall, both from the house's middle.
        private static readonly Vector3 PoFrom = new Vector3(10.5f, 4.4f, -11.5f), PoSecond = new Vector3(-7f, 4.4f, -14f),
            PoSlot = new Vector3(4f, 0f, -4f);

        private IEnumerator RundPosterSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("poster", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var sky = SaveSky();
            var screen = (Screen.width, Screen.height, Screen.fullScreenMode);
            bool noAgain = BuildMode.NoAgain, noMenu = BuildMode.NoMenuAtStart, makeAll = Icons.MakeAll;
            var hidden = new List<GameObject>();
            BuildMode.NoAgain = true;
            BuildMode.NoMenuAtStart = true;
            Info("[poster] bypass: the house is planted as records and painted by Overlay.PaintAll, the garden is put by BuildMode.Put, the camera is put in place");
            try
            {
                yield return SetHour(LampDay);
                SetWeather(FindWeathers("poster").Clear);
                foreach (var lut in UnityEngine.Object.FindObjectsOfType<DigitalRuby.SimpleLUT.SimpleLUT>())
                {
                    lut.Brightness = 0f;
                    lut.Contrast = 0f;
                }
                Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
                yield return Wait(4f);
                Check("poster: the pictures are 1920 x 1080", Screen.width == 1920 && Screen.height == 1080, $"{Screen.width}x{Screen.height}");
                var ready = new Outcome();
                yield return Guard("poster: the house", ScHouse(p, ready), 300f);
                if (!ready.Ok) yield break;
                yield return Guard("poster: the garden", PoGarden(p), 300f);
                PoHideMap(hidden);
                yield return Guard("poster: building", PoBuilding(p), 240f);
                yield return Guard("poster: the Build window", PoWindow(p), 420f);
                yield return Guard("poster: Paint Mode", PoPaint(p), 180f);
                yield return Guard("poster: the world kept", PoKeep(), 150f);
            }
            finally
            {
                foreach (var o in hidden)
                    if (o != null) o.SetActive(true);
                Icons.MakeAll = makeAll;
                BuildMode.NoAgain = noAgain;
                BuildMode.NoMenuAtStart = noMenu;
                KitProbe.Window(p)?.Close();
                RestoreSky(sky);
                Screen.SetResolution(screen.width, screen.height, screen.fullScreenMode);
            }
            yield return EndCamera();
            _rundDone = true;
        }

        // The finished scene, saved and copied out before RundAfter empties the map again: it holds what is new in 0.3.0.
        private IEnumerator PoKeep()
        {
            bool answered = false, saved = false;
            ModSaves.SaveNow(this, ok => { saved = ok; answered = true; });
            yield return WaitFor(() => answered, 60f);
            _store.Flush();
            var slot = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(_file));
            var to = System.IO.Path.Combine(CatDir, "poster-world");
            int files = 0;
            foreach (var f in System.IO.Directory.GetFiles(slot, "*", System.IO.SearchOption.AllDirectories))
            {
                var dest = System.IO.Path.Combine(to, f.Substring(slot.Length + 1));
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest));
                System.IO.File.Copy(f, dest, true);
                files++;
            }
            System.IO.File.Copy(_file, System.IO.Path.Combine(CatDir, "poster-scene.wobblymap"), true);
            Check("poster: the finished world is saved and copied out", saved && files > 0, $"saved {saved}, {files} files, {RunaRecords().Count} records");
            Info($"[poster] kept world: slot {SaveSlot.Value}, folder {System.IO.Path.GetFileName(slot)}");
        }

        private IEnumerator PoGarden(ModPlayer p)
        {
            var targets = new List<Overlay.PaintTarget>();
            var colours = new List<string>();
            void Add(string id, int side, string colour)
            {
                targets.Add(new Overlay.PaintTarget { Id = id, Side = side });
                colours.Add(colour);
            }
            var outside = new Dictionary<string, string>
            {
                { "sc-s1", PoTurquoise }, { "sc-s2", PoPink }, { "sc-s3", PoYellow }, { "sc-e1", PoOrange }, { "sc-e2", PoBlue },
                { "sc-n3", PoGreen }, { "sc-n2", PoPink }, { "sc-n1", PoOrange }, { "sc-w2", PoBlue }, { "sc-w1", PoGreen },
            };
            foreach (var w in outside) Add(w.Key, 1, w.Value);
            int tile = 0;
            foreach (var x in new[] { -4f, 0f, 4f })
            {
                foreach (var z in new[] { -2f, 2f }) Add($"sc-r{x}{z}", 0, tile++ % 2 == 0 ? PoRed : PoPurple);
                tile++;   // a checkerboard
            }
            var rails = new[] { PoRed, PoYellow, PoGreen, PoBlue, PoPurple, PoOrange, PoPink, PoTurquoise };
            for (int i = 0; i < rails.Length; i++) Add("sc-fence" + i, 0, rails[i]);

            var things = new (string Name, Vector3 At, string Colour)[]
            {
                ("Trampoline", new Vector3(-4.7f, -0.3f, -7f), null), ("Bouncy Castle", new Vector3(8f, -0.3f, 9f), null),
                ("Convertible", new Vector3(8.8f, -0.3f, -0.5f), PoRed), ("Cactus", new Vector3(-8f, -0.3f, -3f), null),
                ("Cactus 2", new Vector3(7.4f, -0.3f, 4f), null), ("Flower Pot", new Vector3(-2.3f, -0.3f, -5f), null),
                ("Flower Pot", new Vector3(8f, -0.3f, -5.5f), null),
                // Seen through the missing wall.
                ("table", new Vector3(3.6f, 0f, -1.6f), PoYellow), ("chair", new Vector3(4.8f, 0f, -1.4f), PoBlue),
            };
            foreach (var thing in things)
            {
                var item = RunaItems().FirstOrDefault(i => i.Name == thing.Name && ModWorldObjects.IsKnown(i.Key))
                    ?? RunaItems().FirstOrDefault(i => !i.Unsafe && i.Size <= 3f && ModWorldObjects.IsKnown(i.Key)
                        && i.Name.IndexOf(thing.Name, System.StringComparison.OrdinalIgnoreCase) >= 0);
                if (item == null) { Info($"[poster] the menu has no '{thing.Name}'"); continue; }
                var id = new List<string>();
                yield return PtThing(p, item, thing.At, id);
                Info($"[poster] {item.Name} at {thing.At}: {(id.Count == 1 ? "put" : "not put")}");
                if (id.Count == 1 && thing.Colour != null) Add(id[0], 0, thing.Colour);
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
            }
            int painted = Overlay.PaintAll(targets, i => MapOverlay.Paint.Plain(colours[i]), p);
            Info($"[poster] painted {painted} of {targets.Count}");
            yield return Wait(2f);
        }

        // The game's round map with the clock, by its type's name; what was switched off is put back at the end.
        private void PoHideMap(List<GameObject> hidden)
        {
            foreach (var m in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
            {
                var name = m.GetType().Name;
                if (!(m.transform is RectTransform) || !(name == "UIPlayerBasedMapCanvas" || name.Contains("Minimap"))) continue;
                Info($"[poster] map hidden: {name} on '{m.gameObject.name}'");
                if (m.gameObject.activeSelf)
                {
                    m.gameObject.SetActive(false);
                    hidden.Add(m.gameObject);
                }
            }
            if (hidden.Count == 0) Info("[poster] no map found to hide");
        }

        private IEnumerator PoLook(ModPlayer p, Vector3 from, Vector3 aim, string what) =>
            RundCamera(p, _ptAt + from, _ptAt + aim, "poster, " + what);

        private IEnumerator PoBuilding(ModPlayer p)
        {
            // The wall is copied where it stands, taken away, and held again: Copy, Delete and "the last thing again".
            yield return PtBuildMode(p);
            BuildMode.NoAgain = false;
            yield return PoLook(p, new Vector3(4f, 3f, -10f), PoSlot + Vector3.up * 2.6f, "the wall to copy");
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 15f, "the copy of the wall");
            Check("poster: the wall is copied", BuildMode.HeldBy(p) != null, "");
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            yield return PoLook(p, new Vector3(4f, 3f, -10f), PoSlot + Vector3.up * 2.6f, "the wall to take away");
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(2f);
            Check("poster: the front right wall is gone", PtRec("sc-s3") == null, $"{RundOutline(p)}");
            yield return Tap(p, ModFlyButton.TurnLeft);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 15f, "the wall again");
            yield return PoHeld(p, "poster-1-building", PoFrom, PoSlot, true);
            // For choice: the wall a step out to the right, the room open behind it.
            yield return PoHeld(p, "poster-1c-wall-beside", PoFrom, new Vector3(7.5f, -0.3f, -6f), false);
            yield return PoHeld(p, "poster-1b-building-second", PoSecond, PoSlot, true);
            yield return Tap(p, ModFlyButton.Back);
            BuildMode.NoAgain = true;
            yield return Wait(1f);
        }

        private IEnumerator PoHeld(ModPlayer p, string name, Vector3 from, Vector3 aim, bool atPlace)
        {
            yield return PoLook(p, from, aim, name);
            yield return Wait(2f);
            var held = BuildMode.HeldBy(p);
            float off = held == null ? -1f : Vector3.Distance(held.GameObject.transform.position, _ptAt + PoSlot);
            Check($"{name}: a wall is in the hand", held != null, $"'{RundTitle(p)}', outline {RundOutline(p)}");
            if (atPlace) Check($"{name}: it is at its place", held != null && off < 0.6f, $"{off:F2} m off the slot");
            yield return Shot(name);
        }

        private IEnumerator PoWindow(ModPlayer p)
        {
            yield return PtBuildMode(p);
            yield return PoLook(p, PoFrom, PoSlot, "behind the window");
            Icons.MakeAll = true;
            foreach (var (name, tab) in new[] { ("poster-2-catalogue", "things"), ("poster-2b-catalogue", "outdoors"),
                ("poster-2c-catalogue", "decoration"), ("poster-3-catalogue-2", "house"), ("poster-3b-catalogue-vehicles", "vehicles") })
            {
                if (KitProbe.Window(p)?.Title != BuildMenu.Title)
                {
                    yield return Tap(p, MenuKeys.Open);
                    yield return Wait(1f);
                }
                var w = KitProbe.Window(p);
                Check($"{name}: the Build window is open", w?.Title == BuildMenu.Title, w?.Title ?? "no window");
                if (w == null) continue;
                w.TabId = tab;
                yield return Wait(2f);
                int have = 0, total = 0;
                for (float until = Time.unscaledTime + 150f; Time.unscaledTime < until;)
                {
                    if (Icons.Progress(out have, out total) && have >= total) break;
                    yield return Wait(2f);
                }
                yield return Wait(4f);
                Check($"{name}: the pictures are made", total > 0 && have >= total, $"{have} of {total}");
                yield return Shot(name);
            }
            KitProbe.Window(p)?.Close();
            Icons.MakeAll = false;
            yield return Wait(1f);
        }

        private IEnumerator PoPaint(ModPlayer p)
        {
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtColour(p, PtBlue);
            yield return PtStep(p, 0);
            yield return PoLook(p, PoFrom, new Vector3(6f, 2f, -2f), "the brush on a wall");
            yield return Wait(1f);
            Check("poster-4-paint: a wall is outlined", RundOutlined(p) >= 1, $"{RundOutlined(p)} outlined, aimed {Named(PtSession(p).Paint.Aimed)}");
            yield return PpShot("poster-4-paint", p);
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
        }
    }
}
