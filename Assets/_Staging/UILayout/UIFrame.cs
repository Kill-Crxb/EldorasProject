using System.Collections.Generic;
using UnityEngine;

// A piece of HUD the player can move and scale in UI layout mode (Escape > UI). Put it on the
// element's own RectTransform: a hotbar anchor, a resource bar, a status bar.
//
// The default is the element's entry in the base UIPlacementSet (written by the UI workbench), or
// where it sits in the scene when it has none. A saved player layout only ever replaces
// anchoredPosition, scale and size, so the base's anchor point still decides which screen edge the
// element sticks to when the resolution changes. Panel slots carry a frame too, so the workbench can
// place them, but they aren't player-movable and never go into the player's layout.

namespace CrabSystem
{
    // Lookup for the live frames, and the layout last loaded or saved. A frame that turns up after
    // the layout loaded (a panel opened later) takes its saved spot when it registers.
    public static class UILayout
    {
        private static readonly Dictionary<string, UIFrame> frames = new();
        private static readonly Dictionary<string, UIFrameRecord> saved = new();

        public static IEnumerable<UIFrame> Frames => frames.Values;
        public static UIPlacementSet Base { get; private set; }

        // Frames that woke before the base was set take their entry now.
        public static void SetBase(UIPlacementSet set)
        {
            Base = set;

            foreach (var frame in frames.Values)
                frame.ApplyBase();
        }

        public static void Register(UIFrame frame)
        {
            if (string.IsNullOrEmpty(frame.Id))
            {
                Debug.LogError($"[UILayout] {frame.name} has no frame id — it can't be moved or saved.", frame);
                return;
            }

            if (frames.TryGetValue(frame.Id, out var existing) && existing != null && existing != frame)
            {
                Debug.LogError($"[UILayout] '{existing.name}' and '{frame.name}' share the frame id '{frame.Id}'. " +
                               "The second one wins; give each a unique id.", frame);
            }

            frames[frame.Id] = frame;

            if (!frame.PlayerMovable) return;
            if (saved.TryGetValue(frame.Id, out var record))
                frame.Apply(record);
        }

        public static void Unregister(UIFrame frame)
        {
            if (string.IsNullOrEmpty(frame.Id)) return;
            if (frames.TryGetValue(frame.Id, out var found) && found == frame)
                frames.Remove(frame.Id);
        }

        // Frames with no record go back to their default, so applying a layout is the whole layout.
        public static void Apply(UILayoutData data)
        {
            saved.Clear();

            foreach (var record in data.frames)
            {
                if (!string.IsNullOrEmpty(record.id)) saved[record.id] = record;
            }

            foreach (var frame in frames.Values)
            {
                if (!frame.PlayerMovable) continue;

                if (saved.TryGetValue(frame.Id, out var record)) frame.Apply(record);
                else frame.ResetToDefault();
            }
        }

        // Live frames as they sit now, plus saved records for frames that aren't live (a hotbar
        // anchor switched off), so saving never drops a spot the player chose earlier.
        public static UILayoutData Capture()
        {
            var records = new Dictionary<string, UIFrameRecord>(saved);

            foreach (var frame in frames.Values)
            {
                if (frame.PlayerMovable) records[frame.Id] = frame.ToRecord();
            }

            return new UILayoutData { frames = new List<UIFrameRecord>(records.Values) };
        }
    }

    // Before UISlideIn (order 0), so the default is read while the element still sits at rest.
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(RectTransform))]
    public class UIFrame : MonoBehaviour
    {
        [Tooltip("Save key for this element's spot. Write-once: changing it drops every player's saved spot for it.")]
        [SerializeField] private string frameId;

        [Tooltip("Shown on the element while the layout is being edited. Defaults to the object's name.")]
        [SerializeField] private string displayName;

        [Tooltip("Off for panel slots: they are placed with the UI workbench, not by the player in layout mode.")]
        [SerializeField] private bool playerMovable = true;

        [Header("What the player can change")]
        [SerializeField] private bool canScale = true;
        [Tooltip("Bars: stretch the rect itself rather than scaling, so the fill and text stay crisp.")]
        [SerializeField] private bool canResizeWidth;
        [SerializeField] private bool canResizeHeight;
        [SerializeField] private Vector2 minSize = new Vector2(40f, 8f);
        [SerializeField] private Vector2 maxSize = new Vector2(1200f, 120f);

        public string Id => frameId;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public bool PlayerMovable => playerMovable;
        public bool CanScale => canScale;
        public bool CanResizeWidth => canResizeWidth;
        public bool CanResizeHeight => canResizeHeight;
        public Vector2 MinSize => minSize;
        public Vector2 MaxSize => maxSize;

        public RectTransform Rect { get; private set; }
        public float Scale => Rect.localScale.x;
        public Vector2 Size => Rect.rect.size;

        private Vector2 defaultPosition;
        private float defaultScale;
        private Vector2 defaultSize;

        private void Awake()
        {
            Rect = (RectTransform)transform;
            ApplyBase();
        }

        // The base entry wins over the scene: once the workbench has placed a frame, move it with the workbench.
        public void ApplyBase()
        {
            var placement = UILayout.Base != null ? UILayout.Base.Find(frameId) : null;
            if (placement != null) UIPlacements.Apply(Rect, placement);

            defaultPosition = Rect.anchoredPosition;
            defaultScale = Rect.localScale.x;
            defaultSize = Rect.rect.size;
        }

        private void OnEnable() => UILayout.Register(this);

        private void OnDisable() => UILayout.Unregister(this);

        public void Move(Vector2 position) => Rect.anchoredPosition = position;

        public void SetScale(float scale) => Rect.localScale = new Vector3(scale, scale, 1f);

        // Through the current anchors, so it works whether the rect is a fixed size or stretched.
        public void SetSize(Vector2 size)
        {
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
        }

        public void ResetToDefault()
        {
            Move(defaultPosition);
            SetScale(defaultScale);
            SetSize(defaultSize);
        }

        // A record from before sizes were saved reads as size zero: keep the default size then.
        public void Apply(UIFrameRecord record)
        {
            Move(record.position);
            SetScale(record.scale);
            SetSize(record.size == Vector2.zero ? defaultSize : record.size);
        }

        public UIFrameRecord ToRecord() =>
            new UIFrameRecord { id = frameId, position = Rect.anchoredPosition, scale = Scale, size = Size };
    }
}
