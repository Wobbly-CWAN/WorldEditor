// s:farsites, one PC: do the sites H, P and Q of s:far (RunDFar.cs) have free ground? At each site the ground every 4 m
// over the area s:far puts things on, and everything that stands from 0.3 to 4 m above it. Same [SelfTest] FarSites.
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private IEnumerator RundFarSitesSection()
        {
            var text = BindConfig("SelfTest", "FarSites", "-1100,-350;-300,-350;-700,343", "s:far: host, P and Q as x,z;x,z;x,z.").Value;
            var sites = text.Split(';').Select(s => s.Split(',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            var at = new Outcome();
            yield return RundOpenGround("farsites", at);
            if (!at.Ok) yield break;
            // The areas round each site, from FarGrid and FarAtP: x0, x1, z0, z1 beside the site.
            var areas = new (string Name, float[] Area)[]
            {
                ("H", new[] { -2f, 14f, -2f, 14f }), ("P", new[] { -12f, 12f, -22f, 14f }), ("Q", new[] { -22f, 22f, -22f, 22f }),
            };
            for (int i = 0; i < areas.Length; i++)
            {
                var (name, a) = areas[i];
                var site = new Vector3(sites[i][0], 30f, sites[i][1]);
                var reached = new Outcome();
                yield return FarSite(name, site, v => site = v, reached);
                Check($"farsites: {name} is reached and has ground", reached.Ok, FarV(site));
                if (!reached.Ok) continue;
                yield return Wait(4f);
                var heights = new List<float>();
                var found = new Dictionary<string, string>();
                int none = 0;
                var player = LocalPc().GetPlayerTransform().root;
                for (float x = a[0] + 2f; x < a[1]; x += 4f)
                    for (float z = a[2] + 2f; z < a[3]; z += 4f)
                    {
                        var ground = Ground(site.x + x, site.z + z);
                        if (ground == null) { none++; continue; }
                        heights.Add(ground.Value.y);
                        foreach (var c in Physics.OverlapBox(ground.Value + Vector3.up * 2.15f, new Vector3(2f, 1.85f, 2f), Quaternion.identity, _mask, QueryTriggerInteraction.Ignore))
                            if (!Ignored(c) && c.transform.root != player)
                                found[c.transform.root.name + "/" + c.name] = $"at {c.bounds.center:F1}, size {c.bounds.size:F1}";
                    }
                foreach (var f in found.Take(25)) Info($"[farsites] {name} in the way: '{f.Key}' {f.Value}");
                var spread = heights.Count == 0 ? "no ground" : $"ground {heights.Min():F2} to {heights.Max():F2}, site {site.y:F2}";
                Info($"[farsites] {name}: {spread}, {none} points without ground, {found.Count} colliders");
                Check($"farsites: {name} has level ground (within 1 m of the site)", none == 0 && heights.Count > 0 && heights.All(y => Mathf.Abs(y - site.y) <= 1f), spread);
                Check($"farsites: {name} has nothing from 0.3 to 4 m up", found.Count == 0, $"{found.Count} colliders");
                yield return Look("farsites", site + new Vector3(0f, 25f, -40f), site, 1.5f);
                yield return Shot($"rund-farsite-{name}");
                yield return EndCamera();
            }
            _rundDone = true;
        }
    }
}
