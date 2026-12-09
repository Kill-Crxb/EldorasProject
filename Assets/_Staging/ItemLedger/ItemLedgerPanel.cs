using System.Collections.Generic;
using CrabSystem;
using UnityEngine;
using UnityEngine.InputSystem;

// The item ledger in play, for whoever holds the dev item (devItemId, carried or equipped). F4 opens it. Lists every
// copy the ledger knows, filtered All / Tracked / In world / Limbo, with the picked copy's holder and history, and
// the GM actions: Send to Limbo, Give to me, Mark placed. Debug and editor builds only; the server-side role check
// for dev items is GM11, not built yet.
//
// Lives on Debugtools. While open it claims the cursor and holds back actions through UIPanelRegistry, like the
// other windows that aren't panel sides.

public class ItemLedgerPanel : MonoBehaviour
{
    private enum Filter { All, Tracked, InWorld, Limbo }

    private const int WindowId = 0x4C44;
    private static readonly string[] FilterNames = { "All", "Tracked", "In world", "Limbo" };

    [IdRef(IdKind.Item)] [SerializeField] private string devItemId = "keepers_ledger";
    [SerializeField] private Key toggleKey = Key.F4;
    [SerializeField] private float refreshSeconds = 1f;
    [SerializeField] private Vector2 windowSize = new Vector2(560f, 520f);

    private readonly List<ItemLedgerEntry> rows = new List<ItemLedgerEntry>();
    private ItemLedger ledger;
    private SaveManager saves;
    private bool open;
    private Filter filter = Filter.Tracked;
    private string picked = "";
    private string pendingNote = "loot table: ";
    private Rect window;
    private Vector2 listScroll;
    private Vector2 historyScroll;
    private float nextRefresh;
    private string status = "";

    private void Awake()
    {
        if (!Debug.isDebugBuild)
        {
            Destroy(this);
            return;
        }

        window = new Rect(Screen.width - windowSize.x - 10f, 10f, windowSize.x, windowSize.y);
    }

    private void OnEnable()
    {
        UIPanelRegistry.RegisterCursorClaim(IsOpen);
        UIPanelRegistry.RegisterActionBlock(IsOpen);
    }

    private void OnDisable()
    {
        UIPanelRegistry.UnregisterCursorClaim(IsOpen);
        UIPanelRegistry.UnregisterActionBlock(IsOpen);
    }

    private bool IsOpen() => open;

    private void Update()
    {
        if (!Resolve()) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
        {
            open = !open && HoldsDevItem();
            nextRefresh = 0f;
        }
        if (!open || Time.unscaledTime < nextRefresh) return;

        nextRefresh = Time.unscaledTime + refreshSeconds;
        open = HoldsDevItem();
        Refresh();
    }

    private bool Resolve()
    {
        if (ledger != null) return true;
        if (ManagerBrain.Instance == null) return false;

        ledger = ManagerBrain.Instance.GetManager<ItemLedger>();
        saves = ManagerBrain.Instance.GetManager<SaveManager>();
        return ledger != null;
    }

    private ControllerBrain Player => saves != null ? saves.PlayerBrain : null;

    private bool HoldsDevItem()
    {
        ControllerBrain player = Player;
        if (player == null) return false;

        foreach (var entry in ledger.Entries)
            if (entry.DefinitionId == devItemId && entry.holder == player) return true;
        return false;
    }

    private void Refresh()
    {
        rows.Clear();
        foreach (var entry in ledger.Entries)
            if (Shows(entry)) rows.Add(entry);
        rows.Sort(Compare);
    }

    private bool Shows(ItemLedgerEntry entry)
    {
        if (filter == Filter.Tracked) return entry.tracked;
        if (filter == Filter.InWorld) return entry.InWorld;
        if (filter == Filter.Limbo) return !entry.InWorld;
        return true;
    }

    private static int Compare(ItemLedgerEntry a, ItemLedgerEntry b)
    {
        if (a.tracked != b.tracked) return a.tracked ? -1 : 1;
        int byName = string.CompareOrdinal(a.DefinitionId, b.DefinitionId);
        return byName != 0 ? byName : string.CompareOrdinal(a.holderName, b.holderName);
    }

    private void OnGUI()
    {
        if (!open) return;
        window = GUILayout.Window(WindowId, window, DrawWindow, "Item Ledger");
    }

    private void DrawWindow(int id)
    {
        int chosen = GUILayout.Toolbar((int)filter, FilterNames);
        if (chosen != (int)filter)
        {
            filter = (Filter)chosen;
            Refresh();
        }

        GUILayout.Label($"{rows.Count} shown · {ledger.Duplicates.Count} duplicated ids");
        listScroll = GUILayout.BeginScrollView(listScroll, GUILayout.Height(windowSize.y * 0.45f));
        foreach (var entry in rows) DrawRow(entry);
        GUILayout.EndScrollView();

        DrawPicked();
        if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }

    private void DrawRow(ItemLedgerEntry entry)
    {
        string mark = entry.tracked ? "◆ " : "  ";
        string where = entry.InWorld ? $"{entry.place} · {entry.holderName}" : entry.place.ToString();
        string label = $"{mark}{ItemName(entry)}   —   {where}";
        if (GUILayout.Toggle(entry.InstanceId == picked, label, GUI.skin.button)) picked = entry.InstanceId;
    }

    private void DrawPicked()
    {
        ItemLedgerEntry entry = ledger.Get(picked);
        if (entry == null) return;

        ItemDefinition definition = ItemManager.GetDefinition(entry.DefinitionId);
        string cap = definition != null && definition.maxInWorld > 0 ? $" · {ledger.LiveCount(entry.DefinitionId)}/{definition.maxInWorld} in world" : "";
        GUILayout.Label($"{ItemName(entry)} ({entry.InstanceId.Substring(0, 8)}){cap}");
        GUILayout.Label($"{entry.place}  {entry.holderName}  {entry.slotId}");

        historyScroll = GUILayout.BeginScrollView(historyScroll, GUILayout.Height(90f));
        foreach (var e in entry.history)
            GUILayout.Label($"{System.DateTimeOffset.FromUnixTimeSeconds(e.time).ToLocalTime():dd MMM HH:mm}  {e.kind}  {e.detail}");
        GUILayout.EndScrollView();

        if (!entry.tracked) return;
        DrawActions(entry);
    }

    private void DrawActions(ItemLedgerEntry entry)
    {
        GUILayout.BeginHorizontal();
        if (entry.place != ItemPlace.Limbo && GUILayout.Button("Send to Limbo")) Act(ledger.SendToLimbo(entry.InstanceId), "Sent to Limbo.");
        if (!entry.InWorld && GUILayout.Button("Give to me")) Act(ledger.Give(entry.InstanceId, Player), "Given to you.");
        GUILayout.EndHorizontal();

        if (entry.place != ItemPlace.Limbo) return;

        GUILayout.BeginHorizontal();
        pendingNote = GUILayout.TextField(pendingNote);
        if (GUILayout.Button("Mark placed", GUILayout.Width(100f))) Act(ledger.MarkPending(entry.InstanceId, pendingNote), "Marked placed.");
        GUILayout.EndHorizontal();
    }

    private void Act(bool done, string message)
    {
        status = done ? message : "Couldn't do that.";
        Refresh();
    }

    private static string ItemName(ItemLedgerEntry entry)
    {
        ItemDefinition definition = ItemManager.GetDefinition(entry.DefinitionId);
        return definition != null ? definition.displayName : entry.DefinitionId;
    }
}
