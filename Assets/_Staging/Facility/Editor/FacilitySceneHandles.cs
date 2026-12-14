using System.Collections.Generic;
using CrabSystem;
using UnityEditor;
using UnityEngine;

// Drag Bays in the Scene view. Each unlocked Bay on the open scene's Facility gets a flat square handle on the
// walkway over its middle, with its name. Drag it and a ghost shows the cells it would land on, white if it fits,
// red if not; let go to move it (or swap it with the Bay under the pointer, when both fit), through FacilityEdits,
// so it is undoable and the Facility tab redraws. Locked Bays get no handle.
// Tools > Crab > Facility > Scene Handles switches them on and off (kept per user in EditorPrefs).

[InitializeOnLoad]
public static class FacilitySceneHandles
{
    const string MenuPath = "Tools/Crab/Facility/Scene Handles";
    const string PrefKey = "CrabFacility.SceneHandles";
    const float HandleLift = 0.2f;
    const float HandleScale = 0.15f;

    static readonly Color FitsFill = new Color(1f, 1f, 1f, 0.15f);
    static readonly Color BlockedFill = new Color(1f, 0.2f, 0.2f, 0.3f);

    static Facility facility;
    static bool stale = true;
    static int dragSlot = -1;
    static int dragControl;
    static Vector3 dragPoint;
    static readonly Vector3[] corners = new Vector3[4];

    static FacilitySceneHandles()
    {
        SceneView.duringSceneGui += OnSceneGui;
        EditorApplication.hierarchyChanged += MarkStale;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static bool On => EditorPrefs.GetBool(PrefKey, true);

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        EditorPrefs.SetBool(PrefKey, !On);
        SceneView.RepaintAll();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleCheck()
    {
        Menu.SetChecked(MenuPath, On);
        return true;
    }

    static void MarkStale() => stale = true;

    static void OnPlayModeChanged(PlayModeStateChange change) => stale = true;

    static Facility Find()
    {
        if (!stale && facility != null) return facility;
        facility = Object.FindAnyObjectByType<Facility>();
        stale = false;
        return facility;
    }

    static void OnSceneGui(SceneView view)
    {
        if (!On) return;
        Facility found = Find();
        if (found == null || found.Layout == null) return;

        List<BaySlot> slots = FacilityEdits.Slots(found);
        int cell = found.Layout.cellSize;
        Transform frame = found.transform;

        for (int i = 0; i < slots.Count; i++)
        {
            BaySlot slot = slots[i];
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (slot.bay == null || slot.locked) continue;

            RectInt cells = slot.Cells;
            Vector3 centre = frame.TransformPoint(new Vector3(cells.center.x * cell, HandleLift, cells.center.y * cell));
            float size = Mathf.Min(cells.width, cells.height) * cell * HandleScale;

            Handles.color = slot.bay.colour;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider2D(id, centre, frame.up, frame.right, frame.forward, size, Handles.RectangleHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                dragSlot = i;
                dragControl = id;
                dragPoint = moved;
            }
            Handles.Label(centre, slot.bay.displayName);
        }

        if (dragSlot < 0) return;
        if (dragSlot >= slots.Count)
        {
            dragSlot = -1;
            return;
        }

        BaySlot dragged = slots[dragSlot];
        Vector3 local = frame.InverseTransformPoint(dragPoint);
        Vector2Int size2 = dragged.Cells.size;
        var target = new Vector2Int(Mathf.RoundToInt(local.x / cell - size2.x * 0.5f), Mathf.RoundToInt(local.z / cell - size2.y * 0.5f));
        var under = new Vector2Int(Mathf.FloorToInt(local.x / cell), Mathf.FloorToInt(local.z / cell));
        bool fits = FacilityEdits.Fits(found, new RectInt(target, size2), dragSlot);
        int partner = fits ? -1 : FacilityEdits.SwapPartner(found, dragSlot, under);

        if (GUIUtility.hotControl == dragControl)
        {
            RectInt ghost = partner >= 0 ? new RectInt(slots[partner].cell, size2) : new RectInt(target, size2);
            DrawGhost(frame, ghost, cell, fits || partner >= 0);
            return;
        }

        int index = dragSlot;
        dragSlot = -1;
        string result = null;
        if (fits && target != dragged.cell) result = FacilityEdits.Move(found, index, target);
        else if (partner >= 0) result = FacilityEdits.Swap(found, index, partner);
        if (result != null) view.ShowNotification(new GUIContent(result));
    }

    static void DrawGhost(Transform frame, RectInt cells, int cell, bool fits)
    {
        corners[0] = frame.TransformPoint(new Vector3(cells.xMin * cell, HandleLift, cells.yMin * cell));
        corners[1] = frame.TransformPoint(new Vector3(cells.xMin * cell, HandleLift, cells.yMax * cell));
        corners[2] = frame.TransformPoint(new Vector3(cells.xMax * cell, HandleLift, cells.yMax * cell));
        corners[3] = frame.TransformPoint(new Vector3(cells.xMax * cell, HandleLift, cells.yMin * cell));
        Handles.DrawSolidRectangleWithOutline(corners, fits ? FitsFill : BlockedFill, fits ? Color.white : Color.red);
    }
}
