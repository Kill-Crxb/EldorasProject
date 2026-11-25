using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Sets up the UI workbench on the open scene's UI canvas (the one holding UIInputRouter):
// - a UIPlacementBase on the canvas, pointing at UIPlacementSet_Main (created next to this tool if missing);
// - a UIFrame on every UIPanelSlot that lacks one, id from the object's name, not player-movable;
// - a "UIWorkbench" object with a UIPanel (side Tools), the UIWorkbench and InventoryWorkbenchTools.
// Running it again replaces the workbench object and adds frames to any new slots.

namespace CrabSystem
{
    public static class UIWorkbenchBuilder
    {
        private const string SetPath = "Assets/_Staging/UIWorkbench/UIPlacementSet_Main.asset";

        [MenuItem("Tools/CrabSystem/UI/Build UI Workbench")]
        public static void Build()
        {
            var router = Object.FindAnyObjectByType<UIInputRouter>(FindObjectsInactive.Include);
            var canvas = router != null ? router.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null)
            {
                Debug.LogError("[UIWorkbenchBuilder] No UIInputRouter under a canvas in the open scene");
                return;
            }

            AddBase(canvas.gameObject);
            int frames = AddSlotFrames(canvas.transform);
            var workbench = BuildWorkbench(canvas.transform);

            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Selection.activeObject = workbench;

            Debug.Log($"[UIWorkbenchBuilder] UI workbench built; {frames} panel slot(s) got a UIFrame. F12 opens it in play.");
        }

        private static void AddBase(GameObject canvas)
        {
            var placementBase = canvas.GetComponent<UIPlacementBase>();
            if (placementBase == null) placementBase = Undo.AddComponent<UIPlacementBase>(canvas);

            var serialized = new SerializedObject(placementBase);
            var set = serialized.FindProperty("set");
            if (set.objectReferenceValue != null) return;

            set.objectReferenceValue = LoadOrCreateSet();
            serialized.ApplyModifiedProperties();
        }

        private static UIPlacementSet LoadOrCreateSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<UIPlacementSet>(SetPath);
            if (set != null) return set;

            set = ScriptableObject.CreateInstance<UIPlacementSet>();
            AssetDatabase.CreateAsset(set, SetPath);
            AssetDatabase.SaveAssets();
            return set;
        }

        private static int AddSlotFrames(Transform root)
        {
            int added = 0;

            foreach (var slot in root.GetComponentsInChildren<UIPanelSlot>(true))
            {
                if (slot.GetComponent<UIFrame>() != null) continue;

                var frame = new SerializedObject(Undo.AddComponent<UIFrame>(slot.gameObject));
                frame.FindProperty("frameId").stringValue = slot.name.Trim().ToLowerInvariant().Replace(' ', '_');
                frame.FindProperty("playerMovable").boolValue = false;
                frame.FindProperty("canScale").boolValue = false;
                frame.ApplyModifiedPropertiesWithoutUndo();
                added++;
            }

            return added;
        }

        private static GameObject BuildWorkbench(Transform canvas)
        {
            var existing = canvas.GetComponentInChildren<UIWorkbench>(true);
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

            var root = new GameObject("UIWorkbench");
            root.transform.SetParent(canvas, false);

            // The panel shows and hides this empty child; the workbench itself stays active to read F12.
            var content = new GameObject("Content");
            content.transform.SetParent(root.transform, false);

            var panel = new SerializedObject(root.AddComponent<UIPanel>());
            panel.FindProperty("side").enumValueIndex = (int)PanelSide.Tools;
            panel.FindProperty("content").objectReferenceValue = content;
            panel.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<UIWorkbench>();
            root.AddComponent<InventoryWorkbenchTools>();

            Undo.RegisterCreatedObjectUndo(root, "Build UI Workbench");
            return root;
        }
    }
}
