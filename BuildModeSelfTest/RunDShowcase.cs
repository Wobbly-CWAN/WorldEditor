// s:showcase: a small two-room house with a garden, painted, and four full HD pictures of it for the release. The house is
// planted and painted by calls; the front door goes into its wall by hand. The checks only say each picture shows what it
// is for.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BuildModeMod;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string ScOutside = "#f4d9a0", ScWest = "#5fbfb8", ScEast = "#f29ab2", ScFloor = "#a8703c", ScRoof = "#c9503c";
        private const string ScDoor = "3882e005b118e6347a123ef5c487575a";   // the House Front Door

        // Three cells by two, 12 by 8 m, the front to the south. A partition makes a room of two cells and one of one.
        private static readonly (string Id, string Key, float X, float Z, float Yaw)[] ScWalls =
        {
            ("sc-n1", "wall.window", -4f, 4f, 0f), ("sc-n2", "wall", 0f, 4f, 0f), ("sc-n3", "wall.window", 4f, 4f, 0f),
            ("sc-s1", "wall.window", -4f, -4f, 180f), ("sc-s2", "wall", 0f, -4f, 180f), ("sc-s3", "wall.window", 4f, -4f, 180f),
            ("sc-w1", "wall", -6f, -2f, 270f), ("sc-w2", "wall.window", -6f, 2f, 270f),
            ("sc-e1", "wall.window", 6f, -2f, 90f), ("sc-e2", "wall", 6f, 2f, 90f),
            ("sc-m1", "wall.door", 2f, -2f, 90f), ("sc-m2", "wall", 2f, 2f, 90f),
        };

        private IEnumerator RundShowcaseSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("showcase", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var sky = SaveSky();
            var screen = (Screen.width, Screen.height, Screen.fullScreenMode);
            bool noAgain = BuildMode.NoAgain, noMenu = BuildMode.NoMenuAtStart;
            BuildMode.NoAgain = true;
            BuildMode.NoMenuAtStart = true;
            Info("[showcase] bypass: the house is planted as records and painted by Overlay.PaintAll; the camera is put in place");
            try
            {
                yield return SetHour(LampDay);
                SetWeather(FindWeathers("showcase").Clear);
                Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
                yield return Wait(4f);
                Check("showcase: the pictures are 1920 x 1080 or more", Screen.width >= 1920 && Screen.height >= 1080, $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}");
                var ready = new Outcome();
                yield return Guard("showcase: the house", ScHouse(p, ready), 300f);
                if (ready.Ok) yield return Guard("showcase: the pictures", ScPictures(p), 240f);
            }
            finally
            {
                BuildMode.NoAgain = noAgain;
                BuildMode.NoMenuAtStart = noMenu;
                KitProbe.Window(p)?.Close();
                RestoreSky(sky);
                Screen.SetResolution(screen.width, screen.height, screen.fullScreenMode);
            }
            yield return EndCamera();
            _rundDone = true;
        }

        private IEnumerator ScHouse(ModPlayer p, Outcome result)
        {
            result.Ok = false;
            if (!UseFile(RundEmpty())) yield break;
            yield return Wait(1f);
            _ptAt = RundBare(_field + new Vector3(0f, 0f, 16f)) + Vector3.up * 0.3f;
            var records = new StringBuilder();
            foreach (var x in new[] { -4f, 0f, 4f })
                foreach (var z in new[] { -2f, 2f })
                {
                    RundFloorLine(records, $"sc-f{x}{z}", _ptAt + new Vector3(x, 0f, z));
                    RundLine(records, $"sc-r{x}{z}", "roof.tile", _ptAt + new Vector3(x, 4f, z), 0f, 4f, 1.75f, 4f, "red");
                }
            foreach (var w in ScWalls) RundLine(records, w.Id, w.Key, _ptAt + new Vector3(w.X, 0f, w.Z), w.Yaw, 4f, 4f, 0.25f);
            // The garden's fence, open in front of the door. It stands on the ground, 0.3 m under the floor's top.
            var fence = new (float X, float Z, float Yaw)[] { (-8f, -9f, 0f), (-4f, -9f, 0f), (4f, -9f, 0f), (8f, -9f, 0f), (-10f, -7f, 90f), (10f, -7f, 90f), (-10f, -3f, 90f), (10f, -3f, 90f) };
            for (int i = 0; i < fence.Length; i++)
                RundLine(records, "sc-fence" + i, "rail", RundBare(_ptAt + new Vector3(fence[i].X, 0f, fence[i].Z)), fence[i].Yaw, 4f, 1.1f, 0.25f, "white");
            LampLine(records, "sc-lamp1", Shapes.LampDome, _ptAt + new Vector3(-2f, 4f, 0f));
            LampLine(records, "sc-lamp2", Shapes.LampRound, _ptAt + new Vector3(4f, 4f, 0f));
            var planted = new Outcome();
            yield return RundPlant("showcase", records, planted);
            if (!planted.Ok) yield break;

            // The front door, by hand.
            yield return PtBuildMode(p);
            var piece = Pieces.All.First(s => s.Key == ScDoor);
            var slot = RundMap().For(piece.Key).FirstOrDefault(s => s.Kind == SlotKind.Door && s.Wall == "sc-s2");
            Check("showcase: the front wall offers the door a place", slot != null);
            if (slot != null)
            {
                var made = new List<string>();
                yield return PieceInto(p, piece.Key, slot, made, "showcase, the front door");
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(1f);
            }

            // Furniture: the couch, then the menu's own by a word of the name, one each.
            var sofa = RunaItems().FirstOrDefault(i => i.Key == RundBenchSofa);
            var things = new (string Word, Vector3 At)[] { (null, new Vector3(-3.5f, 0f, 2.8f)), ("table", new Vector3(-3.5f, 0f, 0.8f)),
                ("chair", new Vector3(-1.2f, 0f, 0.8f)), ("plant", new Vector3(-5.2f, 0f, 3.2f)), ("shelf", new Vector3(0.6f, 0f, 3.3f)),
                ("bed", new Vector3(4.2f, 0f, 2f)), ("lamp", new Vector3(5.2f, 0f, -3.2f)) };
            foreach (var thing in things)
            {
                var item = thing.Word == null ? sofa : RunaItems().FirstOrDefault(i => i.Kind == 'L' && !i.Unsafe && i.Size <= 3f
                    && i.Name.IndexOf(thing.Word, System.StringComparison.OrdinalIgnoreCase) >= 0 && ModWorldObjects.IsKnown(i.Key));
                if (item == null) { Info($"[showcase] the menu has no '{thing.Word ?? "couch"}'"); continue; }
                var id = new List<string>();
                yield return PtThing(p, item, thing.At, id);
                Info($"[showcase] {item.Name} at {thing.At}: {(id.Count == 1 ? "put" : "not put")}");
                if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
                yield return Wait(0.5f);
            }

            var targets = new List<Overlay.PaintTarget>();
            var colours = new List<string>();
            void Add(string id, int side, string colour)
            {
                targets.Add(new Overlay.PaintTarget { Id = id, Side = side });
                colours.Add(colour);
            }
            foreach (var w in ScWalls)
                if (w.Id.StartsWith("sc-m", System.StringComparison.Ordinal))
                {
                    Add(w.Id, -1, ScWest);
                    Add(w.Id, 1, ScEast);
                }
                else
                {
                    Add(w.Id, 1, ScOutside);
                    Add(w.Id, -1, w.X > 2f ? ScEast : ScWest);
                }
            foreach (var x in new[] { -4f, 0f, 4f })
                foreach (var z in new[] { -2f, 2f })
                {
                    Add($"sc-f{x}{z}", 0, ScFloor);
                    Add($"sc-r{x}{z}", 0, ScRoof);
                }
            int painted = Overlay.PaintAll(targets, i => MapOverlay.Paint.Plain(colours[i]), p);
            yield return Wait(2f);
            Check("showcase: walls, floors and roof are painted", painted == ScWalls.Length + 12, $"{painted} of {ScWalls.Length + 12}");
            result.Ok = true;
        }

        private IEnumerator ScPictures(ModPlayer p)
        {
            // 1: Paint Mode, the room step from outside.
            var ready = new Outcome();
            yield return PtEnter(p, ready);
            if (!ready.Ok) yield break;
            yield return PtColour(p, PtBlue);
            var from = new Vector3(-13f, 4f, -11f);
            yield return PtLook(p, from, new Vector3(-6f, 2f, -2f), "showcase, the house from outside");
            ScClear(from);
            yield return PtStep(p, 1);
            yield return Wait(1f);
            Check("showcase: the joined outside walls are outlined", RundOutlined(p) >= 10 && PtSession(p).Paint.Hud?.ScopePlate.gameObject.activeInHierarchy == true,
                $"{RundOutlined(p)} outlined, aimed {Named(PtSession(p).Paint.Aimed)}");
            yield return PpShot("showcase-1-paint-mode", p);

            // 2: the paint window.
            yield return PpWindow(p, "showcase-2-paint-window");

            // 3 and 4: play views, out of Build Mode, nothing of the hud.
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1.5f);
            yield return ScView("showcase-3-house", new Vector3(-15f, 6f, -13f), new Vector3(0f, 1.5f, 0f));
            yield return ScView("showcase-4-inside", new Vector3(1.2f, 2.7f, -3.2f), new Vector3(-4.5f, 0.8f, 2.5f));
        }

        private void ScClear(Vector3 from) =>
            Check("showcase: the camera is in the open", !Physics.CheckSphere(_ptAt + from, 0.3f, ~0, QueryTriggerInteraction.Ignore), $"{from}");

        private IEnumerator ScView(string name, Vector3 from, Vector3 aim)
        {
            yield return Look("showcase", _ptAt + from, _ptAt + aim, 2f);
            ScClear(from);
            var hidden = new List<Canvas>();
            foreach (var canvas in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (canvas.enabled)
                {
                    canvas.enabled = false;
                    hidden.Add(canvas);
                }
            yield return Shot(name);
            foreach (var canvas in hidden)
                if (canvas != null) canvas.enabled = true;
        }
    }
}
