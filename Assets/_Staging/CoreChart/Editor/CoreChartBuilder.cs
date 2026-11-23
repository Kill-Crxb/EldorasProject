using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Tools > Crab > Stats > Build Core Chart: builds the hexagon core chart and its spend controls under the selected
// UI object (the Stats window's content), in StatIds.Cores order. Re-running replaces the old one. Staging: moves
// into CrabSystem with CoreChartView once it's been played.

public static class CoreChartBuilder
{
    private const string RootName = "CoreChart";
    private const float ChartSize = 300f;
    private const float LabelShare = 1.22f;

    [MenuItem("Tools/Crab/Stats/Build Core Chart")]
    private static void Build()
    {
        RectTransform parent = Selection.activeTransform as RectTransform;
        if (parent == null)
        {
            Debug.LogError("[CoreChartBuilder] Select the UI object to build the chart under (the Stats window's content).");
            return;
        }

        Transform old = parent.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        RectTransform root = NewRect(RootName, parent, new Vector2(ChartSize + 160f, ChartSize + 140f));
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Core Chart");

        RectTransform chartRect = NewRect("Chart", root, new Vector2(ChartSize, ChartSize));
        chartRect.anchoredPosition = new Vector2(0f, 20f);
        CoreRadarGraphic chart = chartRect.gameObject.AddComponent<CoreRadarGraphic>();
        chart.raycastTarget = false;

        CoreChartView view = root.gameObject.AddComponent<CoreChartView>();
        var so = new SerializedObject(view);
        so.FindProperty("chart").objectReferenceValue = chart;

        SerializedProperty axes = so.FindProperty("axes");
        axes.arraySize = StatIds.Cores.Length;
        for (int i = 0; i < StatIds.Cores.Length; i++)
            BuildAxis(axes.GetArrayElementAtIndex(i), chart, chartRect, i);

        BuildSpendControls(so, root);
        so.ApplyModifiedPropertiesWithoutUndo();
        Selection.activeGameObject = root.gameObject;
    }

    private static void BuildAxis(SerializedProperty axis, CoreRadarGraphic chart, RectTransform chartRect, int index)
    {
        string statId = StatIds.Cores[index];
        RectTransform group = NewRect("Axis_" + statId, chartRect, new Vector2(110f, 56f));
        group.anchoredPosition = chart.AxisPoint(index, LabelShare);

        TMP_Text label = NewText("Name", group, statId, 18f, new Vector2(0f, 14f));
        TMP_Text value = NewText("Value", group, "0", 22f, new Vector2(-14f, -12f));
        Button plus = NewButton("Plus", group, "+", new Vector2(34f, -12f), new Vector2(26f, 26f));

        axis.FindPropertyRelative("statId").stringValue = statId;
        axis.FindPropertyRelative("label").objectReferenceValue = label;
        axis.FindPropertyRelative("value").objectReferenceValue = value;
        axis.FindPropertyRelative("plus").objectReferenceValue = plus;
    }

    private static void BuildSpendControls(SerializedObject so, RectTransform root)
    {
        RectTransform spend = NewRect("Spend", root, new Vector2(ChartSize + 120f, 40f));
        spend.anchoredPosition = new Vector2(0f, -(ChartSize * 0.5f + 40f));

        TMP_Text points = NewText("Points", spend, "Points: 0", 20f, new Vector2(-130f, 0f));
        Button confirm = NewButton("Confirm", spend, "Confirm", new Vector2(40f, 0f), new Vector2(100f, 32f));
        Button reset = NewButton("Reset", spend, "Reset", new Vector2(150f, 0f), new Vector2(90f, 32f));

        so.FindProperty("spendControls").objectReferenceValue = spend.gameObject;
        so.FindProperty("pointsLabel").objectReferenceValue = points;
        so.FindProperty("confirmButton").objectReferenceValue = confirm;
        so.FindProperty("resetButton").objectReferenceValue = reset;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    private static TMP_Text NewText(string name, RectTransform parent, string text, float size, Vector2 position)
    {
        RectTransform rect = NewRect(name, parent, new Vector2(110f, 28f));
        rect.anchoredPosition = position;
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static Button NewButton(string name, RectTransform parent, string text, Vector2 position, Vector2 size)
    {
        RectTransform rect = NewRect(name, parent, size);
        rect.anchoredPosition = position;
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.15f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text label = NewText("Label", rect, text, size.y * 0.6f, Vector2.zero);
        label.rectTransform.sizeDelta = size;
        return button;
    }
}
