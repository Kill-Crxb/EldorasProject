using UnityEngine;

// UI workbench tools for the player's inventory panel: resize the bag, fill it with random items,
// add one item, clear it, and size the inventory slot to the grid.
//
// Resizing changes the player's live container contents, so the new size goes into that character's
// save like any other inventory change. "Default size" puts the authored container size back.

namespace CrabSystem
{
    public class InventoryWorkbenchTools : MonoBehaviour, IWorkbenchTools
    {
        private const int MaxMisses = 20;

        [Tooltip("Space kept between the grid and the inventory slot's edge when fitting the slot.")]
        [SerializeField] private Vector2 slotPadding;

        [IdRef(IdKind.Item)]
        [SerializeField] private string itemId;

        private ControllerBrain player;
        private InventoryPanelView view;
        private int columns;
        private int rows;
        private float fillPercent = 50f;
        private string status = "";

        public string Title => "Inventory";

        public void DrawTools()
        {
            if (player == null) player = PlayerBrainAccess.Find();
            var inventory = player != null ? player.Inventory : null;
            var contents = inventory?.GetCurrentContents();

            if (contents == null)
            {
                GUILayout.Label("No player inventory yet.");
                return;
            }

            if (columns == 0) columns = contents.gridWidth;
            if (rows == 0) rows = contents.gridHeight;

            int cells = contents.gridWidth * contents.gridHeight;
            GUILayout.Label($"{contents.gridWidth} × {contents.gridHeight}, {inventory.GetItemCount()} items, " +
                            $"{UsedCells(inventory)} / {cells} cells");

            columns = WorkbenchGUI.Stepper("Columns", columns, 1, 20);
            rows = WorkbenchGUI.Stepper("Rows", rows, 1, 20);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Resize")) Resize(inventory, contents, columns, rows);
            if (GUILayout.Button("Default size")) ResetSize(inventory, contents);
            GUILayout.EndHorizontal();

            fillPercent = WorkbenchGUI.Slider("Fill %", fillPercent, 0f, 100f, "0");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fill")) Fill(inventory, cells);
            if (GUILayout.Button("Clear")) Clear(inventory);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            itemId = GUILayout.TextField(itemId ?? "");
            if (GUILayout.Button("Add item", GUILayout.Width(80f))) Add(inventory);
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Fit slot to grid")) FitSlot();
            GUILayout.Label(status);
        }

        private void Resize(InventorySystem inventory, ContainerContents contents, int width, int height)
        {
#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.Contains(contents))
            {
                status = "The contents are an asset; resizing would change it on disk.";
                return;
            }
#endif
            contents.gridWidth = width;
            contents.gridHeight = height;

            // Re-placing every item packs them into the new shape; what doesn't fit is dropped.
            var items = inventory.GetAllItems();
            inventory.ClearInventory();

            int dropped = 0;
            foreach (var item in items)
            {
                if (!inventory.AddItem(item)) dropped++;
            }

            Panel()?.Rebuild();
            FitSlot();

            status = dropped == 0 ? $"Resized to {width} × {height}." : $"Resized to {width} × {height}; {dropped} item(s) didn't fit and were dropped.";
        }

        private void ResetSize(InventorySystem inventory, ContainerContents contents)
        {
            var authored = inventory.DefaultContainer;
            if (authored == null)
            {
                status = "No authored container to take the size from.";
                return;
            }

            columns = authored.gridWidth;
            rows = authored.gridHeight;
            Resize(inventory, contents, columns, rows);
        }

        private void Fill(InventorySystem inventory, int cells)
        {
            var ids = ItemManager.GetAllItemIds();
            if (ids == null || ids.Length == 0)
            {
                status = "No item definitions loaded.";
                return;
            }

            int target = Mathf.RoundToInt(cells * fillPercent / 100f);
            int added = 0;
            int misses = 0;

            while (UsedCells(inventory) < target && misses < MaxMisses)
            {
                var item = ItemManager.CreateItem(ids[DiceRoll.Range(0, ids.Length)]);
                if (item != null && inventory.AddItem(item)) added++;
                else misses++;
            }

            status = $"Added {added} item(s).";
        }

        private void Add(InventorySystem inventory)
        {
            var item = ItemManager.CreateItem(itemId);
            status = item != null && inventory.AddItem(item) ? $"Added {itemId}." : $"Couldn't add '{itemId}'.";
        }

        private void Clear(InventorySystem inventory)
        {
            inventory.ClearInventory();
            status = "Cleared.";
        }

        // The grid is pinned top-left of its holder at its exact pixel size; the slot is sized around it.
        private void FitSlot()
        {
            var panelView = Panel();
            var grid = panelView != null ? panelView.GridRect : null;
            var slot = panelView != null ? panelView.GetComponentInParent<UIPanelSlot>() : null;

            if (grid == null || slot == null)
            {
                status = "Open the inventory first.";
                return;
            }

            Vector2 size = grid.sizeDelta + slotPadding * 2f;
            var frame = slot.GetComponent<UIFrame>();

            if (frame != null)
            {
                frame.SetSize(size);
                return;
            }

            var rect = (RectTransform)slot.transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
        }

        private InventoryPanelView Panel()
        {
            if (view == null) view = FindAnyObjectByType<InventoryPanelView>(FindObjectsInactive.Include);
            return view;
        }

        private static int UsedCells(InventorySystem inventory)
        {
            int used = 0;

            foreach (var item in inventory.GetAllItems())
            {
                if (item != null && item.IsPlaced) used += item.itemWidth * item.itemHeight;
            }

            return used;
        }
    }
}
