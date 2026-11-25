using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Second half of the workbench: shows each placement in the saved snapshot against the base
// UIPlacementSet (old → new) and writes only the ticked ones into the set.

namespace CrabSystem
{
    public class UIWorkbenchApplyWindow : EditorWindow
    {
        private UIPlacementSet set;
        private UIPlacementSnapshot snapshot;
        private readonly List<bool> ticked = new();
        private Vector2 scroll;

        [MenuItem("Tools/CrabSystem/UI/Apply Workbench Snapshot")]
        public static void Open() => GetWindow<UIWorkbenchApplyWindow>("Workbench Snapshot");

        private void OnEnable()
        {
            var placementBase = FindAnyObjectByType<UIPlacementBase>(FindObjectsInactive.Include);
            if (set == null && placementBase != null) set = placementBase.Set;
            Reload();
        }

        private void Reload()
        {
            snapshot = UIPlacements.LoadSnapshot();
            ticked.Clear();
            if (snapshot == null) return;

            foreach (var _ in snapshot.placements) ticked.Add(true);
        }

        private void OnGUI()
        {
            set = (UIPlacementSet)EditorGUILayout.ObjectField("Base set", set, typeof(UIPlacementSet), false);
            EditorGUILayout.LabelField("Snapshot", UIPlacements.SnapshotPath, EditorStyles.miniLabel);

            if (snapshot == null || snapshot.placements.Count == 0)
            {
                EditorGUILayout.HelpBox("No snapshot. Press Save Snapshot in the workbench (F12 in play) first.", MessageType.Info);
                if (GUILayout.Button("Reload")) Reload();
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < snapshot.placements.Count; i++) DrawRow(i);
            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reload")) Reload();
            GUI.enabled = set != null;
            if (GUILayout.Button("Apply ticked to base")) ApplyTicked();
            GUI.enabled = true;
            if (GUILayout.Button("Delete snapshot")) DeleteSnapshot();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawRow(int index)
        {
            var placement = snapshot.placements[index];
            var current = set != null ? set.Find(placement.id) : null;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            ticked[index] = EditorGUILayout.ToggleLeft(placement.id, ticked[index], EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Base", current != null ? UIPlacements.Describe(current) : "(scene position)");
            EditorGUILayout.LabelField("New", UIPlacements.Describe(placement));
            EditorGUILayout.EndVertical();
        }

        private void ApplyTicked()
        {
            Undo.RecordObject(set, "Apply Workbench Snapshot");

            int applied = 0;
            for (int i = 0; i < snapshot.placements.Count; i++)
            {
                if (!ticked[i]) continue;

                set.Put(snapshot.placements[i]);
                applied++;
            }

            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            ShowNotification(new GUIContent($"Applied {applied} placement(s)"));
        }

        private void DeleteSnapshot()
        {
            if (!EditorUtility.DisplayDialog("Delete snapshot", "Delete the saved workbench snapshot?", "Delete", "Keep")) return;

            File.Delete(UIPlacements.SnapshotPath);
            Reload();
        }
    }
}
