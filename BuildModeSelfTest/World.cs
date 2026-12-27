// Hands, places and travel, from ToolkitSelfTest's worldobjects section (probe 1).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static int _mask;
        private Vector3 _lastStand = CouchAt + new Vector3(0f, 0f, 2f);

        private static bool HasCharacter(PlayerController pc)
        {
            if (!pc) return false;
            var chr = pc.GetPlayerCharacter();
            return chr != null && !chr.IsDead() && chr.GetPlayerBody() != null && pc.GetPlayerTransform() != null;
        }

        /// <summary>A joined or respawned player's character comes some time after the player.</summary>
        private static IEnumerator WaitCharacter(PlayerController pc, Outcome result, float limit = 30f)
        {
            yield return Until(() => HasCharacter(pc), limit, result);
        }

        /// <summary>A second local player with a character to use.</summary>
        private static IEnumerator JoinSecond(Outcome result)
        {
            yield return JoinLocalPlayer(result);
            if (!result.Ok) yield break;
            yield return WaitCharacter(LastJoined, result, 60f);
        }

        // What layers 9 and 18 (the character's) collide with in the game's own matrix. On Game Pass GetIgnoreLayerCollision
        // always says true (the interop reads four bytes of a one-byte answer), so the loop below finds nothing there.
        private const int CharacterMask = 0x356de9d;
        private static bool _matrixAsked;

        private static void ComputeMask()
        {
            var layers = new SortedSet<int>();
            var chr = LocalPc().GetPlayerCharacter();
            if (chr != null)
                foreach (var c in chr.GetComponentsInChildren<Collider>()) if (!c.isTrigger) layers.Add(c.gameObject.layer);
            int mask = 0;
            for (int l = 0; l < 32; l++)
                foreach (int pl in layers)
                    if (!Physics.GetIgnoreLayerCollision(pl, l)) { mask |= 1 << l; break; }
            _mask = mask != 0 ? mask : CharacterMask;
            Info($"[mask] asked 0x{mask:x}, used 0x{_mask:x}");
            CheckLayerAnswers();
        }

        // Layer 9's row of the matrix is CharacterMask, so each of these pairs collides: "ignored" is a wrong answer. Once a run.
        private static void CheckLayerAnswers()
        {
            if (_matrixAsked) return;
            _matrixAsked = true;
            var wrong = Enumerable.Range(0, 32).Where(l => (CharacterMask & (1 << l)) != 0 && Physics.GetIgnoreLayerCollision(9, l)).ToList();
            Check("layer questions: no pair known to collide is answered 'ignored'", wrong.Count == 0,
                wrong.Count == 0 ? "" : "ignored with layer 9: " + string.Join(", ", wrong.Select(l => $"{l} {LayerMask.LayerToName(l)}").ToArray()));
        }

        // Through ModInterop: on Game Pass a direct call throws for the empty Vector3?.
        private static void ForceGrab(RagdollHandJoint hand, GameObject go)
        {
            var grab = ModInterop.Method(typeof(RagdollHandJoint), "ForceGrab", typeof(GameObject), typeof(Vector3?), typeof(bool));
            if (grab == null) throw new System.MissingMethodException("RagdollHandJoint.ForceGrab");
            ModInterop.Call(grab, hand, go, null, true);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }

        private static Bounds Box(GameObject go)
        {
            var cols = go.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToList();
            if (cols.Count == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = cols[0].bounds;
            foreach (var c in cols.Skip(1)) b.Encapsulate(c.bounds);
            return b;
        }

        private static bool Ignored(Collider c)
        {
            if (c == null || c.GetComponentInParent<PlayerCharacter>() != null) return true;
            for (var t = c.transform; t != null; t = t.parent) if (t.name == "WorldBounds") return true;
            return false;
        }

        private static Vector3? Ground(float x, float z) => Ground(x, z, null);

        private static Vector3? Ground(float x, float z, System.Func<Collider, bool> skip)
        {
            foreach (var h in Physics.SphereCastAll(new Vector3(x, 10000f, z), 0.35f, Vector3.down, 20000f, _mask, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!Ignored(h.collider) && (skip == null || !skip(h.collider)) && h.distance > 0f && h.normal.y >= 0.3f) return new Vector3(x, h.point.y, z);
            return null;
        }

        /// <summary>A free place on the floor beside an object with a clear view of it, <paramref name="extra"/> further out.</summary>
        private static Vector3? Stand(GameObject go, float extra)
        {
            var world = Box(go);
            var reach = Mathf.Max(world.extents.x, world.extents.z) + 0.5f + extra;
            var dirs = new[] { new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-1, 0), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) };
            foreach (var raw in dirs)
            {
                var dir = Flat(go.transform.rotation * new Vector3(raw.x, 0f, raw.y));
                var p = world.center + dir * reach;
                var floors = Physics.RaycastAll(new Vector3(p.x, world.max.y + 0.3f, p.z), Vector3.down, 20f, _mask, QueryTriggerInteraction.Ignore)
                    .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).ToList();
                if (floors.Count == 0) continue;
                float floor = floors[0].point.y;
                if (Mathf.Abs(floor - world.min.y) > 0.25f) continue;
                if (Physics.OverlapCapsule(new Vector3(p.x, floor + 0.47f, p.z), new Vector3(p.x, floor + 1.45f, p.z), 0.35f, _mask, QueryTriggerInteraction.Ignore)
                        .Any(c => !Ignored(c))) continue;
                var from = new Vector3(p.x, floor + 1f, p.z);
                var to = world.center - from;
                if (Physics.RaycastAll(from, to.normalized, to.magnitude, _mask, QueryTriggerInteraction.Ignore)
                        .Any(h => !Ignored(h.collider) && !h.collider.transform.IsChildOf(go.transform))) continue;
                return new Vector3(p.x, floor, p.z);
            }
            return null;
        }

        /// <summary>A level shift of this length that puts the object where nothing else is.</summary>
        private static Vector3? FreeShift(GameObject go, float length)
        {
            var box = Box(go);
            for (int i = 0; i < 8; i++)
            {
                var shift = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * length;
                var half = box.extents - new Vector3(0.05f, 0.1f, 0.05f);
                if (!Physics.OverlapBox(box.center + shift + Vector3.up * 0.1f, half, Quaternion.identity, _mask, QueryTriggerInteraction.Ignore)
                        .Any(c => !Ignored(c) && !c.transform.IsChildOf(go.transform))) return shift;
            }
            return null;
        }

        private IEnumerator Place(Vector3 at, Vector3 lookAt)
        {
            var chr = LocalPc().GetPlayerCharacter();
            var rag = chr.GetRagdollController();
            if (rag.IsKnockedout())
            {
                rag.Wakeup(true);
                yield return WaitFor(() => !rag.IsKnockedout(), 10f);
            }
            var f = Flat(lookAt - at);
            chr.SetPlayerPositionAndRotation(at + Vector3.up * 0.15f, f == Vector3.zero ? Quaternion.identity : Quaternion.LookRotation(f), true);
            yield return Wait(0.8f);
        }

        /// <summary>
        /// Place with the player on their feet: the game can leave them limp without a knockout, and moving a limp player puts
        /// the feet at the place and the hips and head up to a body length away.
        /// </summary>
        private IEnumerator PlaceUp(Vector3 at, Vector3 lookAt)
        {
            var up = new Outcome();
            for (int i = 0; i < 3 && !up.Ok; i++)
            {
                LocalPc().GetPlayerCharacter().GetRagdollController().Wakeup(true);
                yield return Place(at, lookAt);
                yield return Until(() =>
                {
                    var chr = LocalPc().GetPlayerCharacter();
                    var hips = LocalPc().GetPlayerTransform().position;
                    var head = chr.GetPlayerBody().GetHead().transform.position;
                    return chr.GetRagdollController().IsActiveRagdoll() && hips.y - at.y >= 0.33f && head.y - hips.y >= 0.55f
                        && new Vector2(hips.x - at.x, hips.z - at.z).magnitude <= 0.25f;
                }, 4f, up);
            }
            Info($"[place] standing {up.Ok} after {up.Seconds:F1} s: hips {LocalPc().GetPlayerTransform().position:F2}, place {at:F2}");
        }

        /// <summary>Loads the area round a point as the game's fast travel does, then lands there.</summary>
        private IEnumerator Travel(float x, float z, System.Func<Vector3?> landing, Outcome result)
        {
            result.Ok = false;
            var loader = new GameObject("ST buildmode chunk loader");
            try
            {
                loader.transform.position = new Vector3(x, 0f, z);
                loader.AddComponent<WorldKeepChunkLoadedLock>();
                var wm = UnityEngine.Object.FindObjectOfType<WorldManager>();
                var chunk = WorldManager.WorldToChunkSpace(new Vector3(x, 0f, z));
                if (wm.IsChunkValid(chunk)) yield return WaitFor(() => wm.IsSceneChunkLoaded(chunk), 30f);
                var tm = UnityEngine.Object.FindObjectOfType<WobblyTerrainManager>();
                if (tm != null)
                {
                    yield return null;
                    tm.UpdateTerrains();
                    yield return null;
                    yield return WaitFor(() => tm.HasFinishedLoadingTerrain(), 20f);
                }
                // Scene objects register one a frame: wait until no new one has appeared for a while.
                int count = -1;
                float last = Time.realtimeSinceStartup, t0 = last;
                while (Time.realtimeSinceStartup - last < 4f && Time.realtimeSinceStartup - t0 < 60f)
                {
                    if (_appeared != count) { count = _appeared; last = Time.realtimeSinceStartup; }
                    yield return null;
                }
                var p = landing();
                if (p == null) { result.Detail = "no place to land"; yield break; }
                LocalPc().GetPlayerCharacter().SetPlayerPositionAndRotation(p.Value + Vector3.up * 0.15f, Quaternion.identity, true);
                result.Ok = true;
            }
            finally { UnityEngine.Object.Destroy(loader); }
            yield return Wait(1f);
        }

        private Vector3? LandingAt(ModWorldObject o) => o != null ? Stand(o.GameObject, 0f) : null;

        /// <summary>To the house with the first couch.</summary>
        private IEnumerator GoHome(Outcome result)
        {
            yield return Travel(CouchAt.x, CouchAt.z, () =>
            {
                var stand = LandingAt(Couch());
                if (stand != null) _lastStand = stand.Value;
                return _lastStand;
            }, result);
        }
    }
}
