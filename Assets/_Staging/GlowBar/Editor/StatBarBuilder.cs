using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Crab > UI > Build Stat Bar: turns the selected UI object into a glowing stat bar (GlowBar + StatBarView),
// set up for equip.load — the PlayerPanel's Load Bar. Keeps the object's size and place; drops a Slider child and the
// object's own Image (the placeholder), and turns its text child into the value readout. Re-running refreshes the
// setup but keeps the view's stat ids. Staging: moves into CrabSystem with GlowBar once it's been played.

public static class StatBarBuilder
{
    private const string MaterialPath = "Assets/_Staging/GlowBar/GlowBar.mat";

    [MenuItem("Tools/Crab/UI/Build Stat Bar")]
    private static void Build()
    {
        RectTransform root = Selection.activeTransform as RectTransform;
        if (root == null)
        {
            Debug.LogError("[StatBarBuilder] Select the UI object to make into a bar (PlayerPanel > Load Bar).");
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Debug.LogError($"[StatBarBuilder] No material at {MaterialPath}.");
            return;
        }

        RemovePlaceholder(root);

        GlowBar bar = root.GetComponent<GlowBar>();
        if (bar == null) bar = Undo.AddComponent<GlowBar>(root.gameObject);
        bar.material = material;
        bar.raycastTarget = false;
        var barSo = new SerializedObject(bar);
        barSo.FindProperty("colours").gradientValue = LoadColours();
        barSo.ApplyModifiedProperties();

        TMP_Text text = root.GetComponentInChildren<TMP_Text>(true);
        if (text != null) StyleText(text);

        StatBarView view = root.GetComponent<StatBarView>();
        if (view == null) view = Undo.AddComponent<StatBarView>(root.gameObject);
        var viewSo = new SerializedObject(view);
        viewSo.FindProperty("bar").objectReferenceValue = bar;
        viewSo.FindProperty("valueText").objectReferenceValue = text;
        viewSo.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
    }

    private static void RemovePlaceholder(RectTransform root)
    {
        Transform slider = root.Find("Slider");
        if (slider != null) Undo.DestroyObjectImmediate(slider.gameObject);

        Image image = root.GetComponent<Image>();
        if (image != null) Undo.DestroyObjectImmediate(image);
    }

    private static void StyleText(TMP_Text text)
    {
        Undo.RecordObject(text, "Build Stat Bar");
        Undo.RecordObject(text.rectTransform, "Build Stat Bar");

        RectTransform rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(12f, 0f);
        rect.offsetMax = new Vector2(-12f, 0f);

        text.text = "Load  0 / 30";
        text.fontSize = 16f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = new Color(1f, 1f, 1f, 0.92f);
        text.raycastTarget = false;
    }

    // Load reads calm at light, warm through medium, hot near the cap.
    private static Gradient LoadColours()
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.20f, 0.90f, 0.85f), 0f),
                new GradientColorKey(new Color(0.55f, 0.95f, 0.45f), 0.35f),
                new GradientColorKey(new Color(1.00f, 0.75f, 0.20f), 0.65f),
                new GradientColorKey(new Color(1.00f, 0.38f, 0.15f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return gradient;
    }
}
