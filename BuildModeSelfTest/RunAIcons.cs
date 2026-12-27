// Run A section 4: the probe's 50 drawn both ways, then every offered icon without the pace, with frame times and memory.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.Profiling;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static Color32[] RunaColours(byte[] rgba)
        {
            if (rgba == null) return null;
            var colours = new Color32[rgba.Length / 4];
            for (int i = 0; i < colours.Length; i++) colours[i] = new Color32(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]);
            return colours;
        }

        // Every second pixel: 128 to 64.
        private static Color32[] RunaSmall(Color32[] big)
        {
            if (big == null) return null;
            var small = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++) small[y * 64 + x] = big[y * 2 * 128 + x * 2];
            return small;
        }

        private static string RunaSky() =>
            $"fog {RenderSettings.fog} {RenderSettings.fogColor}, ambient {RenderSettings.ambientMode} {RenderSettings.ambientLight}, "
            + $"lights on {UnityEngine.Object.FindObjectsOfType<Light>().Count(l => l.type == LightType.Directional && l.enabled)}";

        private static object RunaIconField(string name) => typeof(Icons).GetField(name, RunaStatic).GetValue(null);

        private static IEnumerator RunaFrames(float seconds, List<float> into)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < seconds) { yield return null; into.Add(Time.unscaledDeltaTime * 1000f); }
        }

        private static float RunaMedian(List<float> ms) => ms.Count == 0 ? 0f : ms.OrderBy(x => x).ElementAt(ms.Count / 2);

        // All the camera's steps at once.
        private static byte[] RunaDraw(IconCamera camera, IconParts parts, out float ms)
        {
            var watch = Stopwatch.StartNew();
            ms = 0f;
            if (parts.Count == 0) return null;
            camera.Begin(parts);
            IconStep did;
            do did = camera.Step(IconPace.PartsAStep);
            while (did != IconStep.Done && did != IconStep.Lost);
            var pixels = did == IconStep.Done ? IconMath.Cut(camera.Black, camera.White) : null;
            camera.End();
            ms = (float)watch.Elapsed.TotalMilliseconds;
            return pixels;
        }

        private IEnumerator RunaFifty()
        {
            var camera = new IconCamera();
            string sky = RunaSky();
            var byCamera = new Color32[CatIcons.Length][];
            var byBuffer = new Color32[CatIcons.Length][];
            var cameraMs = new List<float>();
            var bufferMs = new List<float>();
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < CatIcons.Length && watch.Elapsed.TotalSeconds < 90; i++)
            {
                var p = CatIcons[i].Split('|');
                var load = new CatLoad();
                yield return CatLoadAsset(p[1], load);
                try
                {
                    if (load.Result == null) { Info($"[runa] icon {p[2]}: not loaded: {load.Error}"); continue; }
                    // Each way on its own: an exception in one is a line, not a failure.
                    try
                    {
                        var parts = IconParts.FromPrefab(load.Result);
                        byCamera[i] = RunaColours(RunaDraw(camera, parts, out float ms));
                        cameraMs.Add(ms);
                    }
                    catch (Exception e) { Info($"[runa] icon {p[2]} by the camera threw {e}"); }
                    try
                    {
                        var parts = IconParts.FromPrefab(load.Result);
                        var t = Stopwatch.StartNew();
                        byBuffer[i] = RunaColours(IconBuffer.Draw(parts));
                        bufferMs.Add((float)t.Elapsed.TotalMilliseconds);
                    }
                    catch (Exception e) { Info($"[runa] icon {p[2]} by CommandBuffer threw {e}"); }
                }
                finally { load.Release(); }
                yield return null;
            }
            camera.Forget();
            Info($"[runa] light and fog before the 50: {sky}; after: {RunaSky()}");
            // The time of day moves the colours by itself, so only what the icon camera switches is compared.
            Check("runa icons: drawing leaves fog and the directional lights on as they were", RunaSky().Split(' ')[1] == sky.Split(' ')[1] && RunaSky().Split(' ').Last() == sky.Split(' ').Last(), RunaSky());
            Info($"[runa] 50 icons: camera {cameraMs.Count} drawn, median {RunaMedian(cameraMs):F1} ms; CommandBuffer {bufferMs.Count}, median {RunaMedian(bufferMs):F1} ms");
            CatSheet(byCamera, "runa-50-camera.png");
            CatSheet(byBuffer, "runa-50-buffer.png");
        }

        private IEnumerator RunaIcons()
        {
            yield return RunaFifty();

            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var keys = RunaItems().Where(i => i.Kind == Catalogue.Part || ModWorldObjects.IsKnown(i.Key)).Select(i => i.Key).Distinct().ToList();
            var pictures = (IDictionary)RunaIconField("Pictures");
            var failed = (HashSet<string>)RunaIconField("Failed");
            Func<int> made = () => keys.Count(k => pictures.Contains(k));
            Func<int> left = () => keys.Count(k => !pictures.Contains(k) && !failed.Contains(k));
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var closed = new List<float>();
            var making = new List<float>();
            var open = new List<float>();
            using (var log = new LogCapture(true))
            {
                try
                {
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    BuildMode.CameraOf(p)?.Stop();
                    KitProbe.Window(p)?.Close();
                    yield return Wait(3f);
                    yield return RunaFrames(4f, closed);
                    yield return OverField(_field, at);
                    yield return Tap(p, MenuKeys.Open);
                    yield return Wait(1f);
                    if (KitProbe.Window(p)?.Title != BuildMenu.Title) { Check("runa icons: the Build menu opens", false); yield break; }
                    long before = Profiler.GetTotalAllocatedMemoryLong();
                    Info($"[runa] icons: {keys.Count} offered, {made()} there already; memory {CatMemory()}");
                    Icons.NoPace = true;
                    var watch = Stopwatch.StartNew();
                    float said = 0f;
                    while (left() > 0 && watch.Elapsed.TotalSeconds < 300)
                    {
                        // As a cell would: what has its picture or is being made isn't asked again.
                        foreach (var key in keys)
                            if (!pictures.Contains(key)) Icons.For(Catalogue.Find(key), 0, BuildMenu.TabIcon);
                        yield return RunaFrames(5f, making);
                        if (watch.Elapsed.TotalSeconds - said > 30) { said = (float)watch.Elapsed.TotalSeconds; Info($"[runa] icons: {left()} left after {said:F0} s"); }
                    }
                    int done = made();
                    Info($"[runa] icons: {done} of {keys.Count} after {watch.Elapsed.TotalSeconds:F0} s, {left()} never tried; memory {CatMemory()}");
                    yield return Wait(2f);
                    yield return RunaFrames(5f, open);
                    var sheet = keys.Select(k => RunaSmall(RunaColours(Icons.LastPixels(k)))).ToArray();
                    KitProbe.Window(p)?.Close();
                    Icons.Closed(0);
                    yield return Wait(3f);
                    long after = Profiler.GetTotalAllocatedMemoryLong();
                    Info($"[runa] icons: memory after releasing {CatMemory()}");

                    CatSheet(sheet, "runa-icons-all.png", 30, 64);
                    File.WriteAllLines(Path.Combine(CatDir, "runa-icons-all.txt"), keys.Select((k, i) => $"{i} {Catalogue.Find(k).Name} {k}").ToArray());
                    foreach (var name in Icons.Stats.Failed) Info("[runa] icon failed: " + name);
                    float share = keys.Count == 0 ? 0f : 100f * done / keys.Count, grown = (after - before) / 1048576f;
                    RunaValue("icons made %", share.ToString("F1"), "at least 95");
                    RunaValue("median frame menu closed ms", RunaMedian(closed).ToString("F1"), "reported");
                    RunaValue("median frame menu open ms", RunaMedian(open).ToString("F1"), "reported");
                    RunaValue("median frame making icons ms", RunaMedian(making).ToString("F1"), "1.2 x menu open");
                    RunaValue("memory after releasing MB over before", grown.ToString("F0"), "150");
                    Info($"[runa] icon times, median ms: load {RunaMedian(Icons.Stats.LoadMs):F0}, draw {RunaMedian(Icons.Stats.DrawMs):F1}, read {RunaMedian(Icons.Stats.ReadMs):F1}");
                    Check("runa icons: at least 95 % are made", share >= 95f, $"{done} of {keys.Count}; the CommandBuffer way is on its sheet");
                    Check("runa icons: the median frame while making is at most 20 % over the open menu's",
                        making.Count > 0 && RunaMedian(making) <= 1.2f * RunaMedian(open), $"{RunaMedian(making):F1} over {RunaMedian(open):F1} ms");
                    Check("runa icons: memory 3 s after releasing is at most 150 MB over", grown <= 150f, $"{grown:F0} MB");

                    Icons.NoPace = false;
                    yield return Tap(p, MenuKeys.Open);
                    yield return Wait(3f);
                    yield return Shot("runa-menu-from-disk");
                    Check("runa icons: no warning about more than 200 menu icons",
                        !log.Lines.Any(l => l.Contains("Mods have made more than 200 menu icons")));
                }
                finally
                {
                    QualitySettings.vSyncCount = vsync;
                    Application.targetFrameRate = cap;
                }
            }
        }
    }
}
