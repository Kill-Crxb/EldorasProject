using UnityEngine;
using UnityEngine.UI;

// A generic glowing fill bar (Crxb 3 Dec): drawn in one quad by the GlowBar shader, so it reads as a meter rather than
// a slider. The rect is the track; the halo draws in Glow Padding around it. Set(current, max) eases the fill toward
// current / max and colours it from the gradient at that fill; a rise flashes it brighter for a moment, and anything
// over max holds it full and pulses the alarm colour. Drawing only — a view (StatBarView) feeds it values.
// Needs the GlowBar material and TexCoord1 on the canvas, which it turns on itself.

[RequireComponent(typeof(CanvasRenderer))]
public class GlowBar : MaskableGraphic
{
    [Header("Fill")]
    [Tooltip("The fill shown. Set it here to preview; in play the bar eases it toward the last Set.")]
    [Range(0f, 1f)] [SerializeField] private float fill = 0.5f;

    [Tooltip("Fill colour, read at the current fill: left is empty, right is full.")]
    [SerializeField] private Gradient colours = DefaultColours();

    [Tooltip("How quickly the fill catches up to a new value. Higher is snappier.")]
    [Min(0.1f)] [SerializeField] private float ease = 8f;

    [Header("Glow")]
    [Tooltip("Pixels the halo spills past the rect on every side.")]
    [Min(0f)] [SerializeField] private float glowPadding = 12f;

    [Tooltip("Seconds the brightness burst lasts when the value rises.")]
    [Min(0.01f)] [SerializeField] private float surgeSeconds = 0.35f;

    [Header("Over Max")]
    [SerializeField] private Color alarmColour = new Color(1f, 0.12f, 0.08f);

    [Tooltip("Seconds to blend into or out of the alarm colour.")]
    [Min(0.01f)] [SerializeField] private float alarmSeconds = 0.25f;

    private float target;
    private float alarm;
    private float alarmTarget;
    private float surge;
    private bool hasValue;

    public void Set(float current, float max)
    {
        float next = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        alarmTarget = max > 0f && current > max ? 1f : 0f;

        if (hasValue && next > target + 0.0001f) surge = 1f;
        target = next;

        // The first value snaps, so opening the panel doesn't animate up from the preview fill.
        if (!hasValue) fill = next;
        hasValue = true;
        SetVerticesDirty();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (canvas != null) canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        if (m_Material == null) Debug.LogError("[GlowBar] No material; assign GlowBar.mat.", this);
    }

    private void Update()
    {
        if (!hasValue) return;

        bool settled = Mathf.Abs(fill - target) < 0.0005f && alarm == alarmTarget && surge <= 0f;
        if (settled) return;

        float dt = Time.unscaledDeltaTime;
        fill = Mathf.Abs(fill - target) < 0.0005f ? target : Mathf.Lerp(fill, target, 1f - Mathf.Exp(-ease * dt));
        alarm = Mathf.MoveTowards(alarm, alarmTarget, dt / alarmSeconds);
        surge = Mathf.Max(0f, surge - dt / surgeSeconds);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();
        Color tint = Color.Lerp(colours.Evaluate(fill), alarmColour, alarm) * color;
        var state = new Vector4(fill, alarm, surge, 0f);
        float left = -glowPadding;
        float bottom = -glowPadding;
        float right = rect.width + glowPadding;
        float top = rect.height + glowPadding;

        AddVertex(vh, rect, left, bottom, tint, state);
        AddVertex(vh, rect, left, top, tint, state);
        AddVertex(vh, rect, right, top, tint, state);
        AddVertex(vh, rect, right, bottom, tint, state);
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(2, 3, 0);
    }

    // x and y are measured from the track's bottom-left, which is what the shader draws against.
    private static void AddVertex(VertexHelper vh, Rect rect, float x, float y, Color tint, Vector4 state)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = new Vector3(rect.xMin + x, rect.yMin + y);
        vertex.color = tint;
        vertex.uv0 = new Vector4(x, y, rect.width, rect.height);
        vertex.uv1 = state;
        vh.AddVert(vertex);
    }

    private static Gradient DefaultColours()
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(0.25f, 0.85f, 1f), 0f), new GradientColorKey(new Color(0.25f, 0.85f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return gradient;
    }
}
