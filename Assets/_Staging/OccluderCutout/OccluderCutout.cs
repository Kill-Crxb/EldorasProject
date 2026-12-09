using UnityEngine;

// Drives the FlatToon occluder cutout (CrabOccluderCutout.hlsl): anything between the camera
// and the target gets a dithered hole around the target. Presentation only; it writes shader
// globals and nothing else. With Require Block off, the shader's own depth test decides, which
// also catches things with no collider (leaves, cards). With it on, the hole only opens while a
// sphere cast from the camera to the target hits something, and eases in and out.
// The volume fog reads the same globals to thin itself in front of the target.
public class OccluderCutout : MonoBehaviour
{
    [SerializeField] Transform target;
    [Tooltip("Empty uses Camera.main. Only matters for Require Block.")]
    [SerializeField] Camera viewCamera;
    [Tooltip("Centre of the hole above the target's pivot (m).")]
    [SerializeField] float targetHeight = 1.0f;
    [SerializeField, Min(0.05f)] float halfWidth = 0.8f;
    [SerializeField, Min(0.05f)] float halfHeight = 1.2f;
    [Tooltip("Only things at least this far in front of the target are cut (m). Keeps the target's own body and held weapon whole.")]
    [SerializeField, Min(0f)] float margin = 0.8f;
    [SerializeField, Range(0.01f, 1f)] float edgeSoftness = 0.6f;
    [Tooltip("Halftone dot size in pixels. 1 or less uses fine noise instead.")]
    [SerializeField, Min(0f)] float dotSize = 6f;
    [SerializeField] bool requireBlock;
    [SerializeField] LayerMask blockLayers = ~0;
    [SerializeField, Min(0.01f)] float castRadius = 0.3f;
    [SerializeField, Min(0.01f)] float fadeSeconds = 0.2f;

    static readonly int TargetId = Shader.PropertyToID("_CrabCutoutTarget");
    static readonly int ShapeId = Shader.PropertyToID("_CrabCutoutShape");
    static readonly int DitherId = Shader.PropertyToID("_CrabCutoutDither");

    float strength;

    void OnDisable()
    {
        strength = 0f;
        Shader.SetGlobalVector(TargetId, Vector4.zero);
    }

    void LateUpdate()
    {
        if (target == null)
        {
            Shader.SetGlobalVector(TargetId, Vector4.zero);
            return;
        }

        Vector3 point = target.position + Vector3.up * targetHeight;
        float wanted = !requireBlock || Blocked(point) ? 1f : 0f;
        strength = Mathf.MoveTowards(strength, wanted, Time.deltaTime / fadeSeconds);

        Shader.SetGlobalVector(TargetId, new Vector4(point.x, point.y, point.z, strength));
        Shader.SetGlobalVector(ShapeId, new Vector4(halfWidth, halfHeight, margin, edgeSoftness));
        Shader.SetGlobalVector(DitherId, new Vector4(dotSize, 0f, 0f, 0f));
    }

    bool Blocked(Vector3 point)
    {
        Camera cam = viewCamera != null ? viewCamera : Camera.main;
        if (cam == null) return false;

        Vector3 from = cam.transform.position;
        Vector3 toTarget = point - from;
        float distance = toTarget.magnitude - margin;
        if (distance <= 0f) return false;

        return Physics.SphereCast(from, castRadius, toTarget / toTarget.magnitude, out _, distance, blockLayers, QueryTriggerInteraction.Ignore);
    }
}
