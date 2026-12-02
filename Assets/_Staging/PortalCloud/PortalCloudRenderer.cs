using System;
using CrabSystem;
using UnityEngine;
using UnityEngine.Rendering;

// Sky portal (staging). Up to four parts on one phase:
// - cloud shells (Crab/PortalCloud): one parametric mesh drawn as nested
//   instanced shells that the shader shapes into a bell;
// - cloud rings (Crab/PortalRings), optional: flat ink-outlined rings that
//   collapse into the mouth;
// - inflow (Crab/PortalInflow), optional, any number: dust or wind streaks
//   spiralling into the mouth;
// - a window (Crab/PortalWindow), optional: any renderer, normally a child quad.
//   This component finds it (first child renderer when the slot is empty),
//   shows or hides it, places it facing down into the mouth, and drives its
//   opening (_Open) and spin (_WindowSpin) from the portal's phase and swirl.
// This object's transform places, tilts and scales the shells, rings and inflow, with
// the mouth at the pivot and the apex above. Look tuning lives on the
// materials, so portals can share them. This component owns the meshes, the
// draws, and the per-portal animation it pushes through one property block:
// phase (open / close), swirl time, and a seed.
// Draws are issued per camera from beginCameraRendering so it also shows in the
// Scene view outside play mode (turn on Always Refresh there to see it move).
// Presentation only, so it runs on Time rather than an EntityClock.
[ExecuteAlways]
public class PortalCloudRenderer : MonoBehaviour
{
    [Tooltip("Cloud shells (Crab/PortalCloud). Optional if rings are set.")]
    [SerializeField] Material material;
    [Tooltip("Optional: flat cloud rings collapsing into the mouth (Crab/PortalRings).")]
    [SerializeField] Material ringsMaterial;
    [Tooltip("Optional: dust or wind drawn into the mouth (Crab/PortalInflow), one draw each.")]
    [SerializeField] Material[] inflowMaterials;

    [Header("Window")]
    [Tooltip("A renderer using Crab/PortalWindow. Empty: the first renderer among the children.")]
    [SerializeField] Renderer window;
    [SerializeField] bool showWindow = true;
    [Tooltip("Keeps the window facing down into the mouth at this height and size. Off: place it by hand.")]
    [SerializeField] bool placeWindow = true;
    [SerializeField] float windowHeight = 8f;
    [SerializeField, Min(0.01f)] float windowSize = 7f;
    [Tooltip("Turns per second on top of the material's Rotation, on the portal's swirl time.")]
    [SerializeField] float windowSpin = 0.02f;

    [Header("Mesh")]
    [SerializeField, Range(16, 256)] int segments = 128;
    [SerializeField, Range(4, 128)] int cloudRows = 48;
    [SerializeField, Range(2, 32)] int ringRows = 8;
    [SerializeField, Range(1, 32)] int trailRows = 10;

    [Header("Phase")]
    [Tooltip("0 closed, 1 open. Scrub it in the editor; Open and Close animate it.")]
    [SerializeField, Range(0f, 1f)] float phase = 1f;
    [SerializeField] bool openOnEnable = true;
    [SerializeField, Min(0.01f)] float openSeconds = 3f;
    [SerializeField, Min(0.01f)] float closeSeconds = 1.5f;
    [Tooltip("Maps the linear phase to what the shader sees, for both directions.")]
    [SerializeField] AnimationCurve phaseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Swirl")]
    [SerializeField] float timeScale = 1f;
    [Tooltip("Extra swirl speed while the portal is forming; it settles to 1x when fully open.")]
    [SerializeField, Min(0f)] float formingSpinBoost = 4f;
    [Tooltip("Offsets the cloud pattern so two portals don't look or swirl alike.")]
    [SerializeField] int seed;

    public event Action Opened;
    public event Action Closed;

    public float Phase => phase;
    public bool IsOpen => phase >= 1f;

    // Longest step taken in one frame, so a hitch or an editor pause doesn't jump the swirl.
    const float MaxStep = 0.1f;

    static readonly int PortalToWorldId = Shader.PropertyToID("_PortalToWorld");
    static readonly int PortalPhaseId = Shader.PropertyToID("_PortalPhase");
    static readonly int PortalTimeId = Shader.PropertyToID("_PortalTime");
    static readonly int PortalSeedId = Shader.PropertyToID("_PortalSeed");
    static readonly int LayerCountId = Shader.PropertyToID("_LayerCount");
    static readonly int RingCountId = Shader.PropertyToID("_RingCount");
    static readonly int ParticleCountId = Shader.PropertyToID("_ParticleCount");
    static readonly int OpenId = Shader.PropertyToID("_Open");
    static readonly int WindowSpinId = Shader.PropertyToID("_WindowSpin");
    // The built-in quad faces -Z; this turns it to face down the portal's axis.
    static readonly Quaternion WindowFacingDown = Quaternion.Euler(-90f, 0f, 0f);
    static readonly int OuterRadiusId = Shader.PropertyToID("_OuterRadius");
    static readonly int BaseHeightId = Shader.PropertyToID("_BaseHeight");
    static readonly int RiseId = Shader.PropertyToID("_Rise");
    static readonly int MouthRadiusId = Shader.PropertyToID("_MouthRadius");
    static readonly int HeightId = Shader.PropertyToID("_Height");
    static readonly int DepthId = Shader.PropertyToID("_Depth");
    static readonly int DroopId = Shader.PropertyToID("_MouthDroop");
    static readonly int WobbleId = Shader.PropertyToID("_Wobble");
    static readonly int PhaseDropId = Shader.PropertyToID("_PhaseDrop");

    Mesh cloudMesh;
    Mesh ringMesh;
    Mesh trailMesh;
    MaterialPropertyBlock props;
    int direction;
    float swirlTime;
    float lastNow;
    bool dirty = true;

    public void Open()
    {
        direction = 1;
    }

    public void Close()
    {
        direction = -1;
    }

    public void SetPhase(float value)
    {
        phase = Mathf.Clamp01(value);
        direction = 0;
    }

    [ContextMenu("Open")]
    void OpenFromClosed()
    {
        SetPhase(0f);
        Open();
    }

    [ContextMenu("Close")]
    void CloseFromMenu()
    {
        Close();
    }

    void OnEnable()
    {
        dirty = true;
        lastNow = Now();
        if (window == null) window = GetComponentInChildren<Renderer>(true);
        RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
        if (openOnEnable && Application.isPlaying) OpenFromClosed();
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
        ReleaseResources();
    }

    void OnValidate()
    {
        dirty = true;
    }

    void HandleBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        if (material == null && ringsMaterial == null && window == null && !HasInflow()) return;
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
        if (dirty) BuildResources();

        Advance();
        float eased = phaseCurve.Evaluate(phase);

        props.SetMatrix(PortalToWorldId, transform.localToWorldMatrix);
        props.SetFloat(PortalPhaseId, eased);
        props.SetFloat(PortalTimeId, swirlTime);
        props.SetFloat(OpenId, eased);
        props.SetFloat(WindowSpinId, swirlTime * windowSpin);
        props.SetVector(PortalSeedId, new Vector4(seed * 17.13f % 97f, seed * 31.71f % 89f, 0f, 0f));
        UpdateWindow();
        if (eased <= 0f) return;

        Bounds bounds = WorldBounds();
        Draw(material, cloudMesh, LayerCountId, cam, bounds);
        Draw(ringsMaterial, ringMesh, RingCountId, cam, bounds);
        if (!HasInflow()) return;
        foreach (Material inflow in inflowMaterials)
            Draw(inflow, trailMesh, ParticleCountId, cam, bounds);
    }

    void UpdateWindow()
    {
        if (window == null) return;
        if (window.enabled != showWindow) window.enabled = showWindow;
        if (!showWindow) return;
        window.SetPropertyBlock(props);
        PlaceWindow(window.transform);
    }

    // Only writes when something changed, so edit mode doesn't dirty the scene every frame.
    void PlaceWindow(Transform target)
    {
        if (!placeWindow) return;
        if (target.parent != transform) return;
        var position = new Vector3(0f, windowHeight, 0f);
        var scale = Vector3.one * windowSize;
        if (target.localPosition != position) target.localPosition = position;
        if (target.localRotation != WindowFacingDown) target.localRotation = WindowFacingDown;
        if (target.localScale != scale) target.localScale = scale;
    }

    bool HasInflow()
    {
        return inflowMaterials != null && inflowMaterials.Length > 0;
    }

    void Draw(Material drawn, Mesh mesh, int countId, Camera cam, Bounds bounds)
    {
        if (drawn == null) return;
        var rp = new RenderParams(drawn)
        {
            camera = cam,
            matProps = props,
            worldBounds = bounds,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            layer = gameObject.layer
        };
        int count = Mathf.Max(1, Mathf.RoundToInt(drawn.GetFloat(countId)));
        Graphics.RenderMeshPrimitives(rp, mesh, 0, count);
    }

    // Called once per camera; the second camera in a frame sees a zero step.
    void Advance()
    {
        float now = Now();
        float dt = Mathf.Clamp(now - lastNow, 0f, MaxStep);
        lastNow = now;
        StepPhase(dt);

        float spin = 1f + formingSpinBoost * (1f - phaseCurve.Evaluate(phase));
        swirlTime += dt * timeScale * spin;
    }

    void StepPhase(float dt)
    {
        if (direction == 0) return;
        float seconds = direction > 0 ? openSeconds : closeSeconds;
        phase = Mathf.Clamp01(phase + direction * dt / seconds);
        if (direction > 0 && phase >= 1f) Finish(Opened);
        if (direction < 0 && phase <= 0f) Finish(Closed);
    }

    void Finish(Action done)
    {
        direction = 0;
        done?.Invoke();
    }

    static float Now()
    {
        return Application.isPlaying ? Time.time : (float)Time.realtimeSinceStartupAsDouble;
    }

    // One cube round the pivot that holds the farthest reach of either part.
    Bounds WorldBounds()
    {
        float reach = Mathf.Max(CloudReach(), FlatReach(ringsMaterial));
        if (HasInflow())
        {
            foreach (Material inflow in inflowMaterials)
                reach = Mathf.Max(reach, FlatReach(inflow));
        }
        Vector3 scale = transform.lossyScale;
        float largest = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        return new Bounds(transform.position, Vector3.one * (2f * reach * largest));
    }

    // Shells reach up to height + depth + descend-from above the pivot and droop below it.
    float CloudReach()
    {
        if (material == null) return 0f;
        float rim = material.GetFloat(MouthRadiusId) * (1f + material.GetFloat(WobbleId));
        float rise = material.GetFloat(HeightId) + material.GetFloat(DepthId) + material.GetFloat(PhaseDropId);
        return Mathf.Max(rim, rise + material.GetFloat(DroopId));
    }

    // Rings and inflow share the outer radius / base height / rise names. The
    // 1.5 covers ring puffs and inflow height scatter without reading either.
    static float FlatReach(Material flat)
    {
        if (flat == null) return 0f;
        float rim = flat.GetFloat(OuterRadiusId) * 1.5f;
        float rise = Mathf.Abs(flat.GetFloat(BaseHeightId)) + flat.GetFloat(RiseId) * 1.5f;
        return Mathf.Max(rim, rise);
    }

    void BuildResources()
    {
        ReleaseResources();
        props = new MaterialPropertyBlock();
        cloudMesh = BuildSurface(segments, cloudRows);
        ringMesh = BuildSurface(segments, ringRows);
        trailMesh = BuildSurface(1, trailRows);
        dirty = false;
    }

    // x = around 0..1 (the seam column is duplicated so it interpolates cleanly),
    // y = 0..1 down the bell or across a ring. The shaders shape it.
    static Mesh BuildSurface(int around, int down)
    {
        int row = around + 1;
        var vertices = new Vector3[row * (down + 1)];
        var indices = new int[around * down * 6];

        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = new Vector3((i % row) / (float)around, (i / row) / (float)down, 0f);

        for (int q = 0; q < around * down; q++)
        {
            int v = (q / around) * row + q % around;
            int t = q * 6;
            indices[t] = v;
            indices[t + 1] = v + row;
            indices[t + 2] = v + 1;
            indices[t + 3] = v + 1;
            indices[t + 4] = v + row;
            indices[t + 5] = v + row + 1;
        }

        var built = new Mesh { name = "PortalCloudSurface", hideFlags = HideFlags.HideAndDontSave };
        built.SetVertices(vertices);
        built.SetIndices(indices, MeshTopology.Triangles, 0);
        return built;
    }

    void ReleaseResources()
    {
        DestroyOwned(cloudMesh);
        DestroyOwned(ringMesh);
        DestroyOwned(trailMesh);
        cloudMesh = null;
        ringMesh = null;
        trailMesh = null;
        dirty = true;
    }

    static void DestroyOwned(UnityEngine.Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Destroy(owned);
        else DestroyImmediate(owned);
    }

    void OnDrawGizmosSelected()
    {
        if (material == null) return;
        float radius = material.GetFloat(MouthRadiusId);
        float height = material.GetFloat(HeightId);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.7f, 0.4f, 1f, 0.6f);
        Gizmos.DrawWireCube(new Vector3(0f, height * 0.5f, 0f), new Vector3(radius * 2f, height, radius * 2f));
    }
}
