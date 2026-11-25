using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Where a UI element sits when it is open, and how it gets there. One record per UIFrame id.
//
// The anchor is always a single point (a corner, an edge middle or the centre) and the pivot always
// matches it, so "position" reads as "this many pixels in from that point" at any resolution. That is
// the rule that stops elements drifting when an anchor preset changes: the point and the offset are
// stored together and applied together.

namespace CrabSystem
{
    [Serializable]
    public class UIPlacement
    {
        public string id;
        public Vector2 anchor;
        public Vector2 position;
        public Vector2 size;
        public float scale = 1f;

        [Header("Slide (panel slots with a UISlideIn)")]
        public bool slides;
        public ScreenEdge edge;
        public float duration = 0.25f;
        public float delay;

        public UIPlacement Copy() => (UIPlacement)MemberwiseClone();

        public bool SameAs(UIPlacement other)
        {
            if (other == null || other.id != id) return false;
            if (!Near(anchor, other.anchor) || !Near(position, other.position) || !Near(size, other.size)) return false;
            if (Mathf.Abs(scale - other.scale) > 0.001f) return false;
            if (slides != other.slides || edge != other.edge) return false;

            return Mathf.Abs(duration - other.duration) < 0.001f && Mathf.Abs(delay - other.delay) < 0.001f;
        }

        private static bool Near(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 0.0001f;
    }

    // What the workbench saved and the editor's Apply Workbench Snapshot reads. Lives outside Assets.
    [Serializable]
    public class UIPlacementSnapshot
    {
        public int version = 1;
        public List<UIPlacement> placements = new();
    }

    public static class UIPlacements
    {
        public static string SnapshotPath =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), "UserSettings", "UIWorkbench", "snapshot.json");

        public static bool IsPointAnchored(RectTransform rect) => rect.anchorMin == rect.anchorMax;

        public static UIPlacement Capture(RectTransform rect, string id)
        {
            var placement = new UIPlacement();
            CaptureInto(rect, id, placement);
            return placement;
        }

        // Point-anchored rects only. A pivot that doesn't match the anchor is folded into the position,
        // so applying the record puts the element exactly where it is now.
        public static void CaptureInto(RectTransform rect, string id, UIPlacement placement)
        {
            Vector2 size = rect.rect.size;

            placement.id = id;
            placement.anchor = rect.anchorMin;
            placement.position = rect.anchoredPosition + Vector2.Scale(rect.anchorMin - rect.pivot, size) * rect.localScale.x;
            placement.size = size;
            placement.scale = rect.localScale.x;

            var slide = rect.GetComponent<UISlideIn>();
            placement.slides = slide != null && slide.enabled;
            if (slide == null) return;

            placement.edge = slide.FromEdge;
            placement.duration = slide.Duration;
            placement.delay = slide.Delay;
        }

        // Switching a UISlideIn off puts its rect back at its rest spot, so that happens before the write.
        // Switching it on takes the rest spot from where the rect sits, so that happens after.
        public static void Apply(RectTransform rect, UIPlacement placement)
        {
            var slide = rect.GetComponent<UISlideIn>();
            if (slide != null)
            {
                slide.FromEdge = placement.edge;
                slide.Duration = placement.duration;
                slide.Delay = placement.delay;
                if (!placement.slides) slide.enabled = false;
            }

            rect.anchorMin = placement.anchor;
            rect.anchorMax = placement.anchor;
            rect.pivot = placement.anchor;
            rect.sizeDelta = placement.size;
            rect.anchoredPosition = placement.position;
            rect.localScale = new Vector3(placement.scale, placement.scale, 1f);

            if (slide != null && placement.slides) slide.enabled = true;
        }

        // Moves the anchor and pivot to one point without the element moving on screen.
        public static void Reanchor(RectTransform rect, Vector2 point)
        {
            Vector2 size = rect.rect.size;
            Vector3 spot = rect.TransformPoint(Vector2.Scale(point - rect.pivot, size));

            rect.anchorMin = point;
            rect.anchorMax = point;
            rect.pivot = point;
            rect.sizeDelta = size;
            rect.position = spot;
        }

        // Sizes the rect to its children so the box you grab is the panel you see. Pinned children
        // keep their place on screen; stretched ones follow the new size.
        public static void FitToContent(RectTransform rect)
        {
            if (rect.childCount == 0) return;

            var pinned = new List<RectTransform>();
            var spots = new List<Vector3>();
            Bounds bounds = default;
            bool first = true;

            foreach (RectTransform child in rect)
            {
                var childBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rect, child);
                if (first) bounds = childBounds;
                else bounds.Encapsulate(childBounds);
                first = false;

                if (child.anchorMin != child.anchorMax) continue;
                pinned.Add(child);
                spots.Add(child.position);
            }

            Vector2 size = bounds.size;
            Vector3 pivotSpot = rect.TransformPoint((Vector2)bounds.min + Vector2.Scale(rect.pivot, size));

            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
            rect.position = pivotSpot;

            for (int i = 0; i < pinned.Count; i++)
                pinned[i].position = spots[i];
        }

        // Replaces the record with the same id, or adds it.
        public static void Put(List<UIPlacement> list, UIPlacement placement)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id != placement.id) continue;

                list[i] = placement;
                return;
            }

            list.Add(placement);
        }

        public static string Describe(UIPlacement placement)
        {
            if (placement == null) return "—";

            string slide = placement.slides ? $"from {placement.edge} {placement.duration:0.##}s" : "no slide";
            return $"{AnchorName(placement.anchor)} ({placement.position.x:0}, {placement.position.y:0})  " +
                   $"{placement.size.x:0}×{placement.size.y:0}  ×{placement.scale:0.##}  {slide}";
        }

        public static string AnchorName(Vector2 anchor)
        {
            string vertical = anchor.y > 0.75f ? "top" : anchor.y < 0.25f ? "bottom" : "middle";
            string horizontal = anchor.x < 0.25f ? "left" : anchor.x > 0.75f ? "right" : "centre";
            return vertical + "-" + horizontal;
        }

        public static UIPlacementSnapshot LoadSnapshot()
        {
            if (!File.Exists(SnapshotPath)) return null;
            return JsonUtility.FromJson<UIPlacementSnapshot>(File.ReadAllText(SnapshotPath));
        }

        public static void WriteSnapshot(UIPlacementSnapshot snapshot)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SnapshotPath));
            File.WriteAllText(SnapshotPath, JsonUtility.ToJson(snapshot, prettyPrint: true));
        }
    }
}
