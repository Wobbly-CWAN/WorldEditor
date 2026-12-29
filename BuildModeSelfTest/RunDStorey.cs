// s:storey, version 0.2.0: no wall of an upper floor shows under it from the storey below. A two storey house with yellow
// walls below and red ones above, and one red wall 6 cm lower than its place: it shows as every upper wall did before,
// so the pictures and the check by number are seen to find the fault. Pictures "rund-storey-1" to "-6".
using System.Collections;
using System.Collections.Generic;
using System.Text;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string StoreyControl = "st-control";

        private IEnumerator RundStoreySection()
        {
            var sky = SaveSky();
            try { yield return StoreyRun(); }
            finally { RestoreSky(sky); }
        }

        private IEnumerator StoreyRun()
        {
            var at = new Outcome();
            yield return RundOpenGround("storey", at);
            if (!at.Ok) yield break;
            // The house's middle, where s:near builds; l is the top of its ground floor.
            var l = RundBare(_field + new Vector3(-6f, 0f, 16f)) + Vector3.up * 0.25f;

            var records = new StringBuilder();
            var walls = new List<string>();
            var floors = new List<string>();
            void Floor(string id, float x, float y, float z, float depth) =>
                RundFloorLine(records, id, l + new Vector3(x, y, z), 0f, depth);
            void Wall(string id, string key, float x, float y, float z, float yaw, string colour) =>
                RundLine(records, id, key, l + new Vector3(x, y, z), yaw, 4f, 4f, 0.25f, colour);
            void Upper(string id, string key, float x, float z, float yaw)
            {
                Wall(id, key, x, 4.25f, z, yaw, "red");
                walls.Add(id);
            }

            foreach (var (x, z) in new[] { (-2f, -2f), (2f, -2f), (-2f, 2f), (2f, 2f) })
            {
                Floor($"st-ground-{x}-{z}", x, 0f, z, 2.25f);
                string id = $"st-up-floor-{x}-{z}";
                Floor(id, x, 4.25f, z, 0.25f);
                floors.Add(id);
            }

            // Below: no inner walls, and the place (4, 0, 2) stays open.
            Wall("st-low-1", "wall.door", -2f, 0f, 4f, 0f, "yellow");
            Wall("st-low-2", "wall", 2f, 0f, 4f, 0f, "yellow");
            Wall("st-low-3", "wall", -2f, 0f, -4f, 180f, "yellow");
            Wall("st-low-4", "wall", 2f, 0f, -4f, 180f, "yellow");
            Wall("st-low-5", "wall", -4f, 0f, -2f, 270f, "yellow");
            Wall("st-low-6", "wall", -4f, 0f, 2f, 270f, "yellow");
            Wall("st-low-7", "wall", 4f, 0f, -2f, 90f, "yellow");

            Upper("st-up-1", "wall.window", -2f, 4f, 0f);
            Upper("st-up-2", "wall.door", 2f, 4f, 0f);
            Upper("st-up-3", "wall", -2f, -4f, 180f);
            Upper("st-up-4", "wall", 2f, -4f, 180f);
            Upper("st-up-5", "wall", -4f, -2f, 270f);
            Upper("st-up-6", "wall", -4f, 2f, 270f);
            Upper("st-up-7", "wall", 4f, -2f, 90f);
            Upper("st-up-8", "wall.window", 4f, 2f, 90f);
            // Inner: on the seam of two floor pieces, and a doorway.
            Upper("st-seam", "wall", 0f, -2f, 90f);
            Upper("st-inner-door", "wall.door", -2f, 0f, 0f);
            Wall(StoreyControl, "wall", 2f, 4.19f, 0f, 0f, "red");

            var ready = new Outcome();
            yield return RundPlant("storey", records, ready);
            if (!ready.Ok) yield break;

            MeshRenderer Drawn(string id) => RundLive(id)?.GameObject.GetComponent<MeshRenderer>();
            float under = l.y + 4f;
            foreach (string id in walls)
            {
                var drawn = Drawn(id);
                Check($"storey: {id} doesn't show under its floor", drawn != null && drawn.bounds.min.y >= under + 0.005f,
                    drawn == null ? "no renderer" : $"lowest {drawn.bounds.min.y - under:F4} m from the floor's underside");
            }
            var control = Drawn(StoreyControl);
            Check("storey: the check sees the control wall under the floor", control != null && control.bounds.min.y < under - 0.03f,
                control == null ? "no renderer" : $"lowest {control.bounds.min.y - under:F4} m from the floor's underside");
            foreach (string id in floors)
            {
                var drawn = Drawn(id);
                Check($"storey: {id} has its underside at the lower walls' top", drawn != null && Mathf.Abs(drawn.bounds.min.y - under) <= 0.001f,
                    drawn == null ? "no renderer" : $"lowest {drawn.bounds.min.y - under:F4} m off");
            }

            yield return SetHour(LampDay);
            SetWeather(FindWeathers("storey").Clear);
            yield return Wait(8f);
            var p = Player(0);
            yield return RundFly(p, "storey", ready);
            if (!ready.Ok) yield break;
            var views = new[]
            {
                (From: new Vector3(-3f, 1.6f, -3f), Aim: new Vector3(1f, 4f, 1f)),
                (From: new Vector3(3f, 1.6f, -3f), Aim: new Vector3(0f, 4f, -1f)),
                (From: new Vector3(0f, 1f, 0f), Aim: new Vector3(0.3f, 4f, 0.3f)),
                (From: new Vector3(9f, 1.5f, 2f), Aim: new Vector3(4f, 4.1f, 2f)),
                (From: new Vector3(0f, 4.1f, 12f), Aim: new Vector3(0f, 4.1f, 4f)),
                (From: new Vector3(6f, 4.6f, 7f), Aim: new Vector3(4f, 4.05f, 4f)),
            };
            for (int i = 0; i < views.Length; i++)
            {
                yield return RundCamera(p, l + views[i].From, l + views[i].Aim, $"storey, picture {i + 1}");
                yield return Shot($"rund-storey-{i + 1}");
            }
            _rundDone = true;
        }
    }
}
