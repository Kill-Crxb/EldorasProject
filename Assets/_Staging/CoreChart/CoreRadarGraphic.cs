using System;
using UnityEngine;
using UnityEngine.UI;

// The hexagon core chart (Bleach battle-data style, Crxb 23 Nov): a web of rings and spokes, a pending shape for
// points about to be spent, and the filled shape pointing toward each core as it grows. Axis 0 is at the top and the
// rest go clockwise. Drawing only — CoreChartView feeds it values. Graphic doesn't require a CanvasRenderer itself, so
// the builder saved the Chart without one (same fix as PixGrid).

[RequireComponent(typeof(CanvasRenderer))]
public class CoreRadarGraphic : MaskableGraphic
{
    [Header("Web")]
    [SerializeField] private int rings = 4;
    [SerializeField] private float lineWidth = 2f;
    [SerializeField] private Color webColor = new Color(1f, 1f, 1f, 0.35f);
    [Tooltip("Fill inside the outer ring, behind everything else.")]
    [SerializeField] private Color backgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.75f);

    [Header("Shape")]
    [SerializeField] private Color fillColor = new Color(0.35f, 0.75f, 1f, 0.8f);
    [SerializeField] private Color pendingColor = new Color(1f, 0.85f, 0.3f, 0.6f);
    [Tooltip("Smallest share of the radius a shape point sits at, so a core of 0 still shows.")]
    [Range(0f, 0.3f)] [SerializeField] private float floor = 0.05f;

    private float[] values = new float[6];
    private float[] pending = new float[6];
    private float max = 20f;

    public int AxisCount => values.Length;

    public void SetValues(float[] current, float[] toSpend, float outer)
    {
        values = current;
        pending = toSpend;
        max = Mathf.Max(1f, outer);
        SetVerticesDirty();
    }

    // Where an axis reaches at a share of the radius, in this graphic's local space. Labels use it too.
    public Vector2 AxisPoint(int axis, float share)
    {
        float angle = Mathf.PI * 0.5f - axis * Mathf.PI * 2f / AxisCount;
        float radius = Radius * share;
        return rectTransform.rect.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private float Radius => Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (values == null || values.Length < 3) return;

        AddFan(vh, backgroundColor, axis => 1f);
        AddFan(vh, pendingColor, axis => Share(axis, true));
        AddFan(vh, fillColor, axis => Share(axis, false));

        for (int ring = 1; ring <= rings; ring++)
            AddRing(vh, (float)ring / rings);

        for (int axis = 0; axis < AxisCount; axis++)
            AddLine(vh, rectTransform.rect.center, AxisPoint(axis, 1f));
    }

    // A filled hexagon from the centre out to each axis's share of the radius: the background, pending and fill shapes.
    private void AddFan(VertexHelper vh, Color shapeColor, Func<int, float> shareOf)
    {
        int centre = vh.currentVertCount;
        vh.AddVert(rectTransform.rect.center, shapeColor, Vector2.zero);

        for (int axis = 0; axis < AxisCount; axis++)
            vh.AddVert(AxisPoint(axis, shareOf(axis)), shapeColor, Vector2.zero);

        for (int axis = 0; axis < AxisCount; axis++)
            vh.AddTriangle(centre, centre + 1 + axis, centre + 1 + (axis + 1) % AxisCount);
    }

    private float Share(int axis, bool withPending)
    {
        float value = values[axis] + (withPending && pending != null ? pending[axis] : 0f);
        return Mathf.Clamp(value / max, floor, 1f);
    }

    private void AddRing(VertexHelper vh, float share)
    {
        for (int axis = 0; axis < AxisCount; axis++)
            AddLine(vh, AxisPoint(axis, share), AxisPoint((axis + 1) % AxisCount, share));
    }

    private void AddLine(VertexHelper vh, Vector2 from, Vector2 to)
    {
        Vector2 side = Vector2.Perpendicular((to - from).normalized) * lineWidth * 0.5f;
        int start = vh.currentVertCount;
        vh.AddVert(from - side, webColor, Vector2.zero);
        vh.AddVert(from + side, webColor, Vector2.zero);
        vh.AddVert(to + side, webColor, Vector2.zero);
        vh.AddVert(to - side, webColor, Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }
}
