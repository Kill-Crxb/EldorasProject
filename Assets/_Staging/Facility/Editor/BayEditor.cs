using CrabSystem;
using UnityEditor;
using UnityEngine;

// A placed Bay's inspector: Save Bay writes its scene edits (contents moved, props added, terrain kept) back to its
// prefab, the same as the Facility tab's button. The generated slab, rims and ramp are never saved.

[CustomEditor(typeof(Bay))]
public class BayEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var bay = (Bay)target;
        if (Application.isPlaying || !PrefabUtility.IsPartOfPrefabInstance(bay.gameObject)) return;

        EditorGUILayout.Space();
        if (GUILayout.Button("Save Bay")) PrefabUtility.ApplyPrefabInstance(bay.gameObject, InteractionMode.UserAction);
    }
}
