using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// The facility's bird's-eye grid drawn like a spreadsheet: columns A, B, C... run east and rows 1, 2, 3... run north,
// with row 1 at the bottom like a chessboard. Each Bay is a block of its colour over its cells, with its name and
// range (Arena A2, Grove A1–C3). A ghost outlines where a new Bay would go, white if it fits and red if not.
// UI Toolkit, so the dashboard shows it now and an in-game GM panel can later.
// One pointer handler on the whole map works out the cell; everything drawn on it ignores the pointer. Press picks a
// cell; holding and moving drags from it (Dragging each time the cell under the pointer changes, Dropped on release),
// and the owner decides what a drag means. Cells off the map are reported too, so the owner can show a red ghost.
// The map takes keyboard focus when clicked and passes keys on (KeyPressed). The owner can supply each Bay's colour
// and caption (for groups, hidden and locked Bays) and an aim cell, marked with a small square.

namespace CrabSystem
{
    public class FacilityMap : VisualElement
    {
        const float CellPixels = 72f;
        const float HeaderPixels = 22f;
        const float PickedBorder = 3f;

        static readonly Color EmptyColour = new Color(0.2f, 0.2f, 0.2f);
        static readonly Color LineColour = new Color(0.1f, 0.1f, 0.1f);
        static readonly Color HeaderColour = new Color(0.7f, 0.7f, 0.7f);
        static readonly Color TextColour = new Color(0.08f, 0.08f, 0.08f);
        static readonly Color GhostColour = new Color(1f, 1f, 1f, 0.25f);
        static readonly Color BlockedColour = new Color(1f, 0.2f, 0.2f, 0.35f);
        static readonly Color AimColour = new Color(1f, 0.85f, 0.2f);
        const float AimPixels = 12f;

        private Vector2Int size;
        private Vector2Int pressCell;
        private Vector2Int dragCell;
        private bool dragging;

        public event Action<Vector2Int> CellClicked;
        public event Action<Vector2Int, Vector2Int> Dragging;
        public event Action<Vector2Int, Vector2Int> Dropped;
        public event Action<KeyCode, EventModifiers> KeyPressed;

        public Func<BaySlot, Color> Colour = slot => slot.bay.colour;
        public Func<BaySlot, string> Caption = slot => $"{slot.bay.displayName}\n{RangeName(slot.Cells)}";
        public Vector2Int? Aim;

        public static string CellName(Vector2Int cell) => $"{(char)('A' + cell.x)}{cell.y + 1}";

        public static string RangeName(RectInt cells) =>
            cells.width == 1 && cells.height == 1 ? CellName(cells.min) : $"{CellName(cells.min)}–{CellName(cells.max - Vector2Int.one)}";

        public FacilityMap()
        {
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<KeyDownEvent>(OnKeyDown);
            focusable = true;
        }

        public void Show(Vector2Int mapSize, IReadOnlyList<BaySlot> slots, Vector2Int picked, RectInt ghost = default, bool ghostFits = true)
        {
            Clear();
            size = new Vector2Int(Mathf.Min(mapSize.x, 26), mapSize.y);
            style.width = HeaderPixels + size.x * CellPixels;
            style.height = HeaderPixels + size.y * CellPixels;

            for (int x = 0; x < size.x; x++)
                Text(((char)('A' + x)).ToString(), Left(x), 0f, CellPixels, HeaderPixels, HeaderColour);
            for (int y = 0; y < size.y; y++)
                Text((y + 1).ToString(), 0f, Top(y + 1), HeaderPixels, CellPixels, HeaderColour);

            foreach (Vector2Int cell in new RectInt(Vector2Int.zero, size).allPositionsWithin)
                Block(new RectInt(cell, Vector2Int.one), EmptyColour);

            foreach (BaySlot slot in slots)
            {
                if (slot.bay == null) continue;
                VisualElement block = Block(slot.Cells, Colour(slot));
                block.Add(Label(Caption(slot), TextColour));
            }

            if (Aim.HasValue && OnMap(Aim.Value))
            {
                var aim = new VisualElement { pickingMode = PickingMode.Ignore };
                aim.style.position = Position.Absolute;
                aim.style.left = Left(Aim.Value.x) + 4f;
                aim.style.top = Top(Aim.Value.y + 1) + CellPixels - AimPixels - 4f;
                aim.style.width = AimPixels;
                aim.style.height = AimPixels;
                aim.style.backgroundColor = AimColour;
                Add(aim);
            }

            if (ghost.width > 0) SetBorder(Block(ghost, ghostFits ? GhostColour : BlockedColour), 2f, Color.white);

            VisualElement mark = Block(new RectInt(picked, Vector2Int.one), Color.clear);
            SetBorder(mark, PickedBorder, Color.white);
        }

        float Left(int x) => HeaderPixels + x * CellPixels;

        float Top(int yMax) => HeaderPixels + (size.y - yMax) * CellPixels;

        VisualElement Block(RectInt cells, Color colour)
        {
            var block = new VisualElement { pickingMode = PickingMode.Ignore };
            block.style.position = Position.Absolute;
            block.style.left = Left(cells.xMin);
            block.style.top = Top(cells.yMax);
            block.style.width = cells.width * CellPixels;
            block.style.height = cells.height * CellPixels;
            block.style.backgroundColor = colour;
            block.style.justifyContent = Justify.Center;
            SetBorder(block, 1f, LineColour);
            Add(block);
            return block;
        }

        void Text(string text, float left, float top, float width, float height, Color colour)
        {
            Label label = Label(text, colour);
            label.style.position = Position.Absolute;
            label.style.left = left;
            label.style.top = top;
            label.style.width = width;
            label.style.height = height;
            Add(label);
        }

        static Label Label(string text, Color colour)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.color = colour;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        static void SetBorder(VisualElement element, float width, Color colour)
        {
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftColor = colour;
            element.style.borderRightColor = colour;
            element.style.borderTopColor = colour;
            element.style.borderBottomColor = colour;
        }

        Vector2Int CellAt(Vector2 local)
        {
            int x = Mathf.FloorToInt((local.x - HeaderPixels) / CellPixels);
            int row = Mathf.FloorToInt((local.y - HeaderPixels) / CellPixels);
            return new Vector2Int(x, size.y - 1 - row);
        }

        bool OnMap(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < size.x && cell.y < size.y;

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0) return;
            Vector2Int cell = CellAt(evt.localPosition);
            if (!OnMap(cell)) return;

            pressCell = cell;
            dragCell = cell;
            dragging = false;
            Focus();
            this.CapturePointer(evt.pointerId);
            CellClicked?.Invoke(cell);
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (!this.HasPointerCapture(evt.pointerId)) return;
            Vector2Int cell = CellAt(evt.localPosition);
            if (cell == dragCell) return;

            dragCell = cell;
            dragging = true;
            Dragging?.Invoke(pressCell, cell);
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (!this.HasPointerCapture(evt.pointerId)) return;
            this.ReleasePointer(evt.pointerId);
            if (dragging) Dropped?.Invoke(pressCell, dragCell);
            dragging = false;
        }

        void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.None) return;
            KeyPressed?.Invoke(evt.keyCode, evt.modifiers);
            evt.StopPropagation();
        }
    }
}
