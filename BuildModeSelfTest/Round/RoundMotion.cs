// Whether things move: each one's parts are compared with where they were when the watch began. The same file, byte for
// byte, in both test projects.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HawkNetworking;
using UnityEngine;

namespace Round
{
    internal sealed class Mover
    {
        internal readonly string Name;
        internal readonly GameObject Go;
        /// <summary>Also counts as moving when something new comes into the world close by, as a cannon's ball.</summary>
        internal readonly bool Shoots;
        /// <summary>The most any part has turned, in degrees, and gone from its place, in m.</summary>
        internal float Turned, Shifted;
        internal bool Shot;

        private Transform[] _parts;
        private Quaternion[] _turns;
        private Vector3[] _places;

        internal Mover(string name, GameObject go, bool shoots = false)
        {
            Name = name;
            Go = go;
            Shoots = shoots;
        }

        internal bool Moved => Turned > 10f || Shifted > 0.3f || Shot;

        internal string Said => $"{Name} {Turned:F0} deg {Shifted:F1} m{(Shot ? ", shot" : "")}";

        /// <summary>Until all have moved, or for so many seconds.</summary>
        internal static IEnumerator Watch(IList<Mover> all, float seconds)
        {
            foreach (var one in all)
            {
                one._parts = one.Go == null ? new Transform[0] : one.Go.GetComponentsInChildren<Transform>();
                one._turns = one._parts.Select(t => t.rotation).ToArray();
                one._places = one._parts.Select(t => t.position).ToArray();
                one.Turned = one.Shifted = 0f;
                one.Shot = false;
            }
            var before = all.Any(m => m.Shoots) ? new HashSet<int>(Networked().Select(n => n.GetInstanceID())) : null;
            float from = Time.realtimeSinceStartup, look = from + 0.5f;
            while (Time.realtimeSinceStartup - from < seconds && !all.All(m => m.Moved))
            {
                foreach (var one in all)
                    for (int i = 0; i < one._parts.Length; i++)
                    {
                        if (one._parts[i] == null) continue;
                        one.Turned = Math.Max(one.Turned, Quaternion.Angle(one._turns[i], one._parts[i].rotation));
                        one.Shifted = Math.Max(one.Shifted, Vector3.Distance(one._places[i], one._parts[i].position));
                    }
                if (before != null && Time.realtimeSinceStartup >= look)
                {
                    look = Time.realtimeSinceStartup + 0.5f;
                    foreach (var other in Networked())
                    {
                        if (before.Contains(other.GetInstanceID())) continue;
                        foreach (var one in all)
                            if (one.Shoots && one.Go != null && Vector3.Distance(one.Go.transform.position, other.transform.position) < 30f) one.Shot = true;
                    }
                }
                yield return null;
            }
        }

        internal static HawkNetworkBehaviour[] Networked() => UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>();
    }
}
