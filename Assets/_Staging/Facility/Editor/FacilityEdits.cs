using System;
using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The edits every Facility tool shares: the Facility tab, the Scene view handles (FacilitySceneHandles) and the
// Build X Bay menus. In edit mode edits go to the layout asset (undoable, and an undo or redo rebuilds the Bays); in
// play they go to the live Facility's slots, so the asset is never written in play. Commit applies them and raises
// Changed so every view redraws. Locked slots refuse moves, turns, swaps, shelving and removal.
//
// PlaceFree is the one auto-placement for builders: a Bay already on the map or the shelf is left alone; otherwise it
// goes on the free spot nearest the layout's aim cell (or the cell the builder asks for).

[InitializeOnLoad]
public static class FacilityEdits
{
    public const string UndoPrefix = "Facility: ";

    public static event Action Changed;

    static FacilityEdits()
    {
        Undo.undoRedoEvent += OnUndoRedo;
    }

    public static List<BaySlot> Slots(Facility facility) => Application.isPlaying ? facility.Slots : facility.Layout.slots;

    public static int SlotAt(List<BaySlot> slots, Vector2Int cell)
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].bay != null && slots[i].Cells.Contains(cell)) return i;
        return -1;
    }

    public static bool Fits(Facility facility, RectInt cells, int ignore = -1, int ignoreToo = -1)
    {
        Vector2Int size = facility.Layout.mapSize;
        if (cells.xMin < 0 || cells.yMin < 0 || cells.xMax > size.x || cells.yMax > size.y) return false;

        List<BaySlot> slots = Slots(facility);
        for (int i = 0; i < slots.Count; i++)
            if (i != ignore && i != ignoreToo && slots[i].bay != null && slots[i].Cells.Overlaps(cells)) return false;
        return true;
    }

    // The Bay the dragged one would swap with if dropped on this cell: another unlocked Bay whose cells and the
    // dragged Bay's can trade south-west corners without either leaving the map or landing on a third Bay.
    public static int SwapPartner(Facility facility, int index, Vector2Int cell)
    {
        List<BaySlot> slots = Slots(facility);
        int other = SlotAt(slots, cell);
        if (other < 0 || other == index || slots[index].locked || slots[other].locked) return -1;

        var moved = new RectInt(slots[other].cell, slots[index].Cells.size);
        var back = new RectInt(slots[index].cell, slots[other].Cells.size);
        if (moved.Overlaps(back)) return -1;
        if (!Fits(facility, moved, index, other) || !Fits(facility, back, index, other)) return -1;
        return other;
    }

    public static string Move(Facility facility, int index, Vector2Int cell)
    {
        BaySlot slot = Slots(facility)[index];
        if (slot.locked) return $"{slot.bay.displayName} is locked.";
        if (cell == slot.cell) return null;
        if (!Fits(facility, new RectInt(cell, slot.Cells.size), index))
            return $"{slot.bay.displayName} doesn't fit at {FacilityMap.RangeName(new RectInt(cell, slot.Cells.size))}: off the map or over another Bay.";

        Record(facility, $"move {slot.bay.displayName}");
        slot.cell = cell;
        Commit(facility);
        return $"Moved {slot.bay.displayName} to {FacilityMap.RangeName(slot.Cells)}.";
    }

    public static string Swap(Facility facility, int index, int other)
    {
        List<BaySlot> slots = Slots(facility);
        BaySlot a = slots[index];
        BaySlot b = slots[other];
        Record(facility, $"swap {a.bay.displayName} and {b.bay.displayName}");
        (a.cell, b.cell) = (b.cell, a.cell);
        Commit(facility);
        return $"Swapped {a.bay.displayName} and {b.bay.displayName}.";
    }

    public static void Record(Facility facility, string what)
    {
        if (!Application.isPlaying) Undo.RecordObject(facility.Layout, UndoPrefix + what);
    }

    public static void Commit(Facility facility)
    {
        if (Application.isPlaying)
        {
            facility.Apply(false);
        }
        else
        {
            EditorUtility.SetDirty(facility.Layout);
            facility.Build();
            EditorSceneManager.MarkSceneDirty(facility.gameObject.scene);
        }
        Changed?.Invoke();
    }

    public static bool PlaceFree(BayDefinition bay, FacilityLayout layout) => PlaceFree(bay, layout, layout.aim);

    public static bool PlaceFree(BayDefinition bay, FacilityLayout layout, Vector2Int aim)
    {
        if (layout.slots.Exists(s => s.bay == bay) || layout.shelf.Exists(s => s.bay == bay)) return true;
        if (!FreeSpot(layout, bay.span, aim, out Vector2Int best)) return false;

        Undo.RecordObject(layout, $"{UndoPrefix}place {bay.displayName}");
        layout.slots.Add(new BaySlot { bay = bay, cell = best });
        EditorUtility.SetDirty(layout);
        AssetDatabase.SaveAssets();
        Changed?.Invoke();
        return true;
    }

    // The south-west cell of the free spot of this size nearest the aim; ties go to the southmost, then westmost.
    public static bool FreeSpot(FacilityLayout layout, Vector2Int size, Vector2Int aim, out Vector2Int best)
    {
        bool found = false;
        best = default;
        int bestDistance = int.MaxValue;
        for (int y = 0; y + size.y <= layout.mapSize.y; y++)
        for (int x = 0; x + size.x <= layout.mapSize.x; x++)
        {
            var rect = new RectInt(new Vector2Int(x, y), size);
            if (layout.slots.Exists(s => s.bay != null && s.Cells.Overlaps(rect))) continue;

            int distance = (rect.position - aim).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = rect.position;
            found = true;
        }
        return found;
    }

    static void OnUndoRedo(in UndoRedoInfo info)
    {
        if (Application.isPlaying || !info.undoName.StartsWith(UndoPrefix)) return;
        Facility facility = UnityEngine.Object.FindAnyObjectByType<Facility>();
        if (facility == null || facility.Layout == null) return;

        facility.Build();
        EditorSceneManager.MarkSceneDirty(facility.gameObject.scene);
        Changed?.Invoke();
    }
}
