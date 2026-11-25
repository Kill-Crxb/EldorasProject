using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only runtime tool for placing UI. F12 opens it. Open a panel's slots from the Panels list, pick a
// frame (a HUD element or a panel slot), set its anchor point, drag it to its open spot, choose the edge
// it slides in from and preview the slide. Per-window test tools (IWorkbenchTools) on this object are
// drawn underneath.
//
// Save Snapshot writes the frames that changed to UserSettings/UIWorkbench/snapshot.json. Nothing reaches
// the base until Tools > CrabSystem > UI > Apply Workbench Snapshot writes the ticked ones into the
// UIPlacementSet, so a bad test session can't overwrite anything on its own.
//
// The UIPanel (side Tools) on this object frees the cursor and pauses gameplay input while it's open.
// Clicks still reach the uGUI underneath, so a drag that starts on a button presses it as well.
// Removed outside the editor and development builds.

namespace CrabSystem
{
    [RequireComponent(typeof(UIPanel))]
    public class UIWorkbench : MonoBehaviour
    {
        private static readonly Vector2[] AnchorPoints =
        {
            new(0f, 1f), new(0.5f, 1f), new(1f, 1f),
            new(0f, 0.5f), new(0.5f, 0.5f), new(1f, 0.5f),
            new(0f, 0f), new(0.5f, 0f), new(1f, 0f),
        };

        private const int WindowId = 0x5742;

        private static readonly ScreenEdge[] Edges = { ScreenEdge.Left, ScreenEdge.Right, ScreenEdge.Top, ScreenEdge.Bottom };

        [SerializeField] private Key toggleKey = Key.F12;
        [SerializeField] private float gridSize = 8f;
        [SerializeField] private bool gridOn = true;
        [SerializeField] private float windowWidth = 340f;
        [SerializeField] private Color outlineColour = new(1f, 0.85f, 0.2f, 1f);

        private UIPanel panel;
        private IWorkbenchTools[] tools;

        // First and last settled placement of every frame seen while the workbench was open.
        private readonly Dictionary<string, UIPlacement> start = new();
        private readonly Dictionary<string, UIPlacement> latest = new();
        private readonly UIPlacement scratch = new();
        private readonly Vector3[] corners = new Vector3[4];

        private UIFrame selected;
        private UISlideIn slide;
        private Camera canvasCamera;
        private Rect window;
        private Vector2 scroll;
        private GUIStyle heading;
        private bool dragging;
        private Vector2 dragStartLocal;
        private Vector2 dragStartPosition;
        private bool looping;
        private bool previewOut;
        private string status = "";

        private void Awake()
        {
            if (!Debug.isDebugBuild)
            {
                Destroy(gameObject);
                return;
            }

            panel = GetComponent<UIPanel>();
            tools = GetComponents<IWorkbenchTools>();
            window = new Rect(10f, 10f, windowWidth, 0f);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame) panel.Toggle();

            if (!panel.IsOpen)
            {
                if (looping) StopLoop();
                return;
            }

            Track();
            Loop();
        }

        // Records settled spots only: a slot halfway through its slide isn't where it lives.
        private void Track()
        {
            foreach (var frame in UILayout.Frames)
            {
                if (!Trackable(frame)) continue;

                UIPlacements.CaptureInto(frame.Rect, frame.Id, scratch);
                if (!start.ContainsKey(frame.Id)) start[frame.Id] = scratch.Copy();
                if (latest.TryGetValue(frame.Id, out var last) && last.SameAs(scratch)) continue;

                latest[frame.Id] = scratch.Copy();
            }
        }

        private static bool Trackable(UIFrame frame)
        {
            if (!UIPlacements.IsPointAnchored(frame.Rect)) return false;

            var frameSlide = frame.GetComponent<UISlideIn>();
            return frameSlide == null || !frameSlide.enabled || frameSlide.IsAtRest;
        }

        private bool Settled() => slide == null || !slide.enabled || slide.IsAtRest;

        private bool Changed(string id) =>
            start.TryGetValue(id, out var first) && latest.TryGetValue(id, out var last) && !first.SameAs(last);

        private void Select(UIFrame frame)
        {
            StopLoop();
            selected = frame;
            slide = frame.GetComponent<UISlideIn>();

            var canvas = frame.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            canvasCamera = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }

        private void Save()
        {
            var snapshot = UIPlacements.LoadSnapshot() ?? new UIPlacementSnapshot();
            int count = 0;

            foreach (var pair in latest)
            {
                if (!Changed(pair.Key)) continue;

                UIPlacements.Put(snapshot.placements, pair.Value.Copy());
                count++;
            }

            UIPlacements.WriteSnapshot(snapshot);
            status = $"Saved {count} changed frame(s). Apply in the editor: Tools > CrabSystem > UI > Apply Workbench Snapshot.";
        }

        private void Revert()
        {
            if (!start.TryGetValue(selected.Id, out var first)) return;
            UIPlacements.Apply(selected.Rect, first);
        }

        private void Loop()
        {
            if (!looping || slide == null || slide.IsPlaying) return;

            if (previewOut) slide.PlayIn();
            else slide.PlayOut(null);

            previewOut = !previewOut;
        }

        private void StopLoop()
        {
            looping = false;
            if (previewOut && slide != null) slide.PlayIn();
            previewOut = false;
        }

        private void OnGUI()
        {
            if (panel == null || !panel.IsOpen) return;

            heading ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };

            window = GUILayout.Window(WindowId, window, DrawWindow, "UI Workbench", GUILayout.Width(windowWidth));
            DrawOutline();
            HandleDrag(Event.current);
        }

        private void DrawWindow(int id)
        {
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Max(200f, Screen.height - 90f)));

            DrawPanels();
            DrawFrames();
            DrawSelected();
            DrawTools();

            GUILayout.EndScrollView();

            GUILayout.Label(status);
            GUILayout.BeginHorizontal();
            gridOn = GUILayout.Toggle(gridOn, $"Snap {gridSize:0}px");
            if (GUILayout.Button("Save Snapshot")) Save();
            if (GUILayout.Button("Close")) panel.Close();
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
        }

        private void DrawPanels()
        {
            GUILayout.Label("Panels", heading);
            DrawPanel(UIPanelRegistry.Left);
            DrawPanel(UIPanelRegistry.Right);
        }

        private static void DrawPanel(UIPanel target)
        {
            if (target == null) return;

            foreach (var slot in target.Slots)
            {
                if (slot == null) continue;

                bool open = target.IsSlotOpen(slot.SlotId);
                if (GUILayout.Toggle(open, $"{target.Side} / {slot.SlotId}") != open) target.ToggleSlot(slot.SlotId);
            }
        }

        private void DrawFrames()
        {
            GUILayout.Label("Frames  (* changed)", heading);

            foreach (var frame in UILayout.Frames)
            {
                string label = (Changed(frame.Id) ? "* " : "") + frame.DisplayName;
                if (GUILayout.Toggle(frame == selected, label) && frame != selected) Select(frame);
            }
        }

        private void DrawSelected()
        {
            GUILayout.Label("Selected", heading);

            if (selected == null)
            {
                GUILayout.Label("Pick a frame.");
                return;
            }

            if (!selected.isActiveAndEnabled)
            {
                GUILayout.Label($"{selected.DisplayName} is hidden. Open its panel.");
                return;
            }

            var rect = selected.Rect;
            GUILayout.Label($"{selected.DisplayName}  [{selected.Id}]");

            if (!UIPlacements.IsPointAnchored(rect))
                GUILayout.Label("Stretched anchors: pick an anchor point before placing it.");

            bool settled = Settled();
            if (!settled) GUILayout.Label(previewOut ? "Off screen. Press Play In to edit." : "Sliding…");

            GUI.enabled = settled;
            DrawAnchorGrid(rect);
            DrawPlacement(rect);
            GUI.enabled = true;

            DrawSlide();
        }

        private void DrawAnchorGrid(RectTransform rect)
        {
            GUILayout.Label("Anchor point");

            for (int row = 0; row < 3; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 3; col++) AnchorButton(rect, AnchorPoints[row * 3 + col]);
                GUILayout.EndHorizontal();
            }
        }

        private static void AnchorButton(RectTransform rect, Vector2 point)
        {
            bool current = UIPlacements.IsPointAnchored(rect) && rect.anchorMin == point;
            if (GUILayout.Button(current ? "●" : "○", GUILayout.Width(28f))) UIPlacements.Reanchor(rect, point);
        }

        private void DrawPlacement(RectTransform rect)
        {
            float step = gridOn ? gridSize : 1f;
            Vector2 size = rect.rect.size;

            GUILayout.Label($"Position {rect.anchoredPosition.x:0}, {rect.anchoredPosition.y:0}   " +
                            $"Size {size.x:0} × {size.y:0}");

            GUILayout.BeginHorizontal();
            GUILayout.Label("Move", GUILayout.Width(70f));
            if (GUILayout.Button("←")) selected.Move(rect.anchoredPosition + new Vector2(-step, 0f));
            if (GUILayout.Button("→")) selected.Move(rect.anchoredPosition + new Vector2(step, 0f));
            if (GUILayout.Button("↑")) selected.Move(rect.anchoredPosition + new Vector2(0f, step));
            if (GUILayout.Button("↓")) selected.Move(rect.anchoredPosition + new Vector2(0f, -step));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Size", GUILayout.Width(70f));
            if (GUILayout.Button("W−")) selected.SetSize(size + new Vector2(-step, 0f));
            if (GUILayout.Button("W+")) selected.SetSize(size + new Vector2(step, 0f));
            if (GUILayout.Button("H−")) selected.SetSize(size + new Vector2(0f, -step));
            if (GUILayout.Button("H+")) selected.SetSize(size + new Vector2(0f, step));
            GUILayout.EndHorizontal();

            float scale = WorkbenchGUI.Slider("Scale", selected.Scale, 0.5f, 2f, "0.00");
            if (!Mathf.Approximately(scale, selected.Scale)) selected.SetScale(scale);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fit to content")) UIPlacements.FitToContent(rect);
            if (GUILayout.Button("Revert")) Revert();
            GUILayout.EndHorizontal();
        }

        private void DrawSlide()
        {
            if (slide == null)
            {
                GUILayout.Label("No UISlideIn: it appears in place.");
                return;
            }

            bool on = GUILayout.Toggle(slide.enabled, "Slides in");
            if (on != slide.enabled && Settled()) slide.enabled = on;
            if (!slide.enabled) return;

            GUILayout.BeginHorizontal();
            GUILayout.Label("From", GUILayout.Width(70f));
            foreach (var edge in Edges)
            {
                if (GUILayout.Toggle(slide.FromEdge == edge, edge.ToString())) slide.FromEdge = edge;
            }
            GUILayout.EndHorizontal();

            slide.Duration = WorkbenchGUI.Slider("Duration", slide.Duration, 0f, 1f, "0.00");
            slide.Delay = WorkbenchGUI.Slider("Delay", slide.Delay, 0f, 0.5f, "0.00");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Play Out") && !looping) { slide.PlayOut(null); previewOut = true; }
            if (GUILayout.Button("Play In") && !looping) { slide.PlayIn(); previewOut = false; }
            bool loop = GUILayout.Toggle(looping, "Loop");
            GUILayout.EndHorizontal();

            if (loop == looping) return;
            if (loop) looping = true;
            else StopLoop();
        }

        private void DrawTools()
        {
            foreach (var tool in tools)
            {
                GUILayout.Label(tool.Title, heading);
                tool.DrawTools();
            }
        }

        private void DrawOutline()
        {
            if (selected == null || !selected.isActiveAndEnabled) return;

            Rect screen = ScreenRect(selected.Rect);
            var box = new Rect(screen.xMin, Screen.height - screen.yMax, screen.width, screen.height);
            var colour = GUI.color;

            GUI.color = outlineColour;
            GUI.DrawTexture(new Rect(box.xMin, box.yMin, box.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.xMin, box.yMax - 2f, box.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.xMin, box.yMin, 2f, box.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.xMax - 2f, box.yMin, 2f, box.height), Texture2D.whiteTexture);
            GUI.color = colour;
        }

        // Measured from where the drag started, so snapping doesn't eat small moves.
        private void HandleDrag(Event e)
        {
            if (selected == null || !selected.isActiveAndEnabled || !Settled())
            {
                dragging = false;
                return;
            }

            var screen = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y);

            if (e.type == EventType.MouseDown && e.button == 0 && !window.Contains(e.mousePosition) &&
                ScreenRect(selected.Rect).Contains(screen))
            {
                dragging = TryLocal(screen, out dragStartLocal);
                dragStartPosition = selected.Rect.anchoredPosition;
                e.Use();
                return;
            }

            if (e.type == EventType.MouseUp) dragging = false;
            if (!dragging || e.type != EventType.MouseDrag) return;
            if (!TryLocal(screen, out var local)) return;

            selected.Move(Snap(dragStartPosition + local - dragStartLocal));
            e.Use();
        }

        private bool TryLocal(Vector2 screen, out Vector2 local) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)selected.Rect.parent, screen, canvasCamera, out local);

        private Vector2 Snap(Vector2 position)
        {
            if (!gridOn || gridSize <= 0f) return position;
            return new Vector2(Mathf.Round(position.x / gridSize) * gridSize, Mathf.Round(position.y / gridSize) * gridSize);
        }

        private Rect ScreenRect(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
