// The names over the markers and the arrowed line from each to the next, in the builder's view only. Main thread.
using System;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using TMPro;
using UnityEngine;

namespace BuildModeMod
{
    internal static class MarkerShow
    {
        private const string RootName = "BuildMode marker names";
        private const float LabelReach = MarkerHand.FarReach;
        private static readonly Dictionary<ModPlayer, List<TextMeshProUGUI>> Texts = new Dictionary<ModPlayer, List<TextMeshProUGUI>>();
        private static bool failed;

        internal static List<MarkerHand.Point> Points(ModWorldObject held)
        {
            var points = new List<MarkerHand.Point>();
            foreach (var rec in Overlay.Markers())
            {
                var live = Overlay.BuiltShape(rec.Id);
                var p = rec.Pos;
                // One in a hand is where the hand has it.
                Vector3 at = live != null && live.IsValid ? live.GameObject.transform.position
                    : p != null ? new Vector3(p[0], p[1], p[2]) : default;
                if (live == held && held != null) continue;
                points.Add(new MarkerHand.Point { Name = rec.Label, Number = MarkerSpec.Number(rec), At = at + Vector3.up * Height(rec),
                    Course = Passed(rec) });
            }
            return points;
        }

        private static bool Passed(MapItem rec) => rec != null && MarkerHand.InCourse(rec.Key, rec.Tags, MarkerSpec.Does(rec));

        private static float Height(MapItem rec) => rec.Size != null && rec.Size.Length == 3 ? rec.Size[1] : 0f;

        internal static void Draw(BuildMode.Session s)
        {
            var player = s.Player;
            var camera = SlotLines.CameraOf(player);
            var held = s.Held != null && s.Held.IsValid && Overlay.IsMarkerPiece(s.Held) ? s.Held : null;
            if (held == null && !Overlay.Markers().Any())
            {
                Hide(player);
                return;
            }
            var points = Points(held);
            if (held != null)
            {
                var (name, number) = Overlay.MarkerNamed(held);
                points.Add(new MarkerHand.Point { Name = name, Number = number, Course = Passed(Overlay.MarkerTemplate(held)),
                    At = held.GameObject.transform.position + Vector3.up * (Overlay.ShapeSize(held)?[1] ?? 0f) });
            }
            if (camera == null || points.Count == 0)
            {
                Hide(player);
                return;
            }
            var segments = new List<(Vector3, Vector3)>();
            foreach (var line in MarkerHand.Lines(points))
            {
                segments.Add(line);
                segments.AddRange(MarkerHand.Head(line.From, line.To));
            }
            LinkLines.DrawSegments(player, segments);
            if (failed) return;
            try { Names(player, camera, points); }
            catch (Exception e)
            {
                failed = true;
                Plugin.L.LogWarning("The markers' names can't be shown: " + e.Message);
            }
        }

        private static void Names(ModPlayer player, Camera camera, List<MarkerHand.Point> points)
        {
            var parent = PaintHud.Parent(player);
            if (parent == null) return;
            if (!Texts.TryGetValue(player, out var texts)) Texts[player] = texts = new List<TextMeshProUGUI>();
            texts.RemoveAll(t => t == null);
            var eye = camera.transform.position;
            var shown = points.Where(p => MarkerHand.Label(p.Name, p.Number) != null && (p.At - eye).sqrMagnitude < LabelReach * LabelReach)
                .OrderBy(p => (p.At - eye).sqrMagnitude).Take(MarkerHand.MostLines).ToList();
            int used = 0;
            foreach (var p in shown)
            {
                var view = camera.WorldToViewportPoint(p.At + Vector3.up * 0.4f);
                if (view.z <= 0f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) continue;
                if (used == texts.Count) texts.Add(PaintHud.Name(parent, RootName));
                var text = texts[used++];
                if (text.transform.parent != parent) text.transform.SetParent(parent, false);
                var rect = text.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(view.x, view.y);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(400f, 30f);
                string said = MarkerHand.Label(p.Name, p.Number);
                if (text.text != said) text.text = said;
                if (!text.gameObject.activeSelf) text.gameObject.SetActive(true);
            }
            for (int i = used; i < texts.Count; i++)
                if (texts[i].gameObject.activeSelf) texts[i].gameObject.SetActive(false);
        }

        internal static void Hide(ModPlayer player)
        {
            if (player == null || !Texts.TryGetValue(player, out var texts)) return;
            foreach (var t in texts)
                if (t != null) UnityEngine.Object.Destroy(t.gameObject);
            Texts.Remove(player);
        }
    }
}
