using CrabSystem;
using UnityEngine;
using UnityEngine.Rendering;

// Ground fog test rig (staging). A compute pass writes a 2D density field around
// the follow target, then one grid mesh is drawn as instanced shells that hug
// the terrain (Crab/GroundFog). Look tuning lives on the material; this
// component owns the grid, the baked heightmap, the density texture and the draws.
// Draws are issued per camera from beginCameraRendering so the fog also shows
// in the Scene view outside play mode.
// The density field, centre and heightmap are also published as globals, so
// Crab/GroundFogVolume (drawn by VolumeFogFeature) can raymarch the same fog in
// 3D. Untick Draw Shells to keep the field running for it without the shells.
// The look the two share (shape, shading, stir, terrain mask) is published from this
// material too, under the same names, so one set of sliders drives both.
[ExecuteAlways]
public class GroundFogRenderer : MonoBehaviour
{
    [SerializeField] Material fogMaterial;
    [SerializeField] ComputeShader densityCompute;
    [SerializeField] Terrain terrain;
    [SerializeField] Transform follow;
    [SerializeField, Min(8f)] float extent = 120f;
    [SerializeField, Range(16, 254)] int gridResolution = 128;
    [SerializeField] bool drawShells = true;
    // The material's Height Cap is measured from this transform's Y; empty = world Y 0.
    [SerializeField] Transform heightCapAnchor;

    // Two density texels per grid cell keeps the field texel-aligned when the
    // snapped centre steps, so it doesn't shimmer as the player walks.
    const int DensityTexelsPerCell = 2;
    // Shells sit on the terrain at any height; culling only needs to be generous.
    const float BoundsHeight = 4000f;

    static readonly int FogCentreId = Shader.PropertyToID("_FogCentre");
    static readonly int FogDensityTexId = Shader.PropertyToID("_FogDensityTex");
    static readonly int FogHeightTexId = Shader.PropertyToID("_FogHeightTex");
    static readonly int TerrainOriginId = Shader.PropertyToID("_FogTerrainOrigin");
    static readonly int TerrainSizeId = Shader.PropertyToID("_FogTerrainSize");
    static readonly int CapBaseYId = Shader.PropertyToID("_FogCapBaseY");
    // Crab/GroundFogVolume leaves these out of its Properties, so it reads the globals.
    static readonly int[] SharedFloatIds = ToIds(
        "_Thickness", "_BaseOffset",
        "_Coverage", "_Billow", "_EdgeSoftness", "_Bands", "_Opacity",
        "_LightTint", "_BottomShade", "_SelfShadow", "_SelfShadowReach", "_LitThreshold", "_LitSoftness",
        "_StirCarve", "_StirPush", "_StirSwirl",
        "_HeightCapOn", "_HeightCap", "_HeightCapFade", "_SlopeMaskOn", "_MaxSlope", "_SlopeFade");
    static readonly int[] SharedColorIds = ToIds("_LitColor", "_ShadeColor");
    static readonly int LayerCountId = Shader.PropertyToID("_LayerCount");
    static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
    static readonly int WarpId = Shader.PropertyToID("_Warp");
    static readonly int WindId = Shader.PropertyToID("_Wind");
    static readonly int FogTimeId = Shader.PropertyToID("_FogTime");
    static readonly int DensityResId = Shader.PropertyToID("_DensityRes");
    static readonly int ResultId = Shader.PropertyToID("_Result");

    Mesh grid;
    RenderTexture densityTex;
    Texture2D heightTex;
    MaterialPropertyBlock props;
    bool dirty = true;

    void OnEnable()
    {
        dirty = true;
        FogSources.Live++;
        RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
        FogSources.Live--;
        ReleaseResources();
        Shader.SetGlobalVector(FogCentreId, Vector4.zero);
    }

    void OnValidate()
    {
        dirty = true;
    }

    [ContextMenu("Rebake Heightmap")]
    void Rebake()
    {
        dirty = true;
    }

    void HandleBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        if (fogMaterial == null || densityCompute == null) return;
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
        if (dirty) BuildResources();

        Vector3 centre = SnappedCentre();
        var centreAndExtent = new Vector4(centre.x, centre.y, centre.z, extent);
        DispatchDensity(centreAndExtent);
        Publish(FogCentreId, centreAndExtent);
        Publish(CapBaseYId, heightCapAnchor != null ? heightCapAnchor.position.y : 0f);
        PublishSharedLook();
        if (!drawShells) return;

        var rp = new RenderParams(fogMaterial)
        {
            camera = cam,
            matProps = props,
            worldBounds = new Bounds(centre, new Vector3(extent * 2f, BoundsHeight, extent * 2f)),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = true,
            layer = gameObject.layer
        };
        int layers = Mathf.Max(1, Mathf.RoundToInt(fogMaterial.GetFloat(LayerCountId)));
        Graphics.RenderMeshPrimitives(rp, grid, 0, layers);
    }

    void DispatchDensity(Vector4 centreAndExtent)
    {
        int res = densityTex.width;
        float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;

        densityCompute.SetVector(FogCentreId, centreAndExtent);
        densityCompute.SetFloat(DensityResId, res);
        densityCompute.SetFloat(FogTimeId, time);
        densityCompute.SetFloat(NoiseScaleId, fogMaterial.GetFloat(NoiseScaleId));
        densityCompute.SetFloat(WarpId, fogMaterial.GetFloat(WarpId));
        densityCompute.SetVector(WindId, fogMaterial.GetVector(WindId));
        densityCompute.SetTexture(0, ResultId, densityTex);

        int groups = Mathf.CeilToInt(res / 8f);
        densityCompute.Dispatch(0, groups, groups, 1);
    }

    // Globals only: the shells keep reading their own material.
    void PublishSharedLook()
    {
        foreach (int id in SharedFloatIds)
            Shader.SetGlobalFloat(id, fogMaterial.GetFloat(id));
        foreach (int id in SharedColorIds)
            Shader.SetGlobalColor(id, fogMaterial.GetColor(id));
    }

    static int[] ToIds(params string[] names)
    {
        var ids = new int[names.Length];
        for (int i = 0; i < names.Length; i++)
            ids[i] = Shader.PropertyToID(names[i]);
        return ids;
    }

    Vector3 SnappedCentre()
    {
        Vector3 p = follow != null ? follow.position : transform.position;
        float cell = extent * 2f / gridResolution;
        return new Vector3(Mathf.Round(p.x / cell) * cell, p.y, Mathf.Round(p.z / cell) * cell);
    }

    void BuildResources()
    {
        ReleaseResources();
        props = new MaterialPropertyBlock();
        grid = BuildGrid(gridResolution);
        densityTex = BuildDensityTexture(gridResolution * DensityTexelsPerCell);
        Publish(FogDensityTexId, densityTex);
        BakeHeightmap();
        dirty = false;
    }

    void BakeHeightmap()
    {
        if (terrain == null)
        {
            // No terrain: flat fog at this object's height.
            Vector3 p = transform.position;
            Publish(FogHeightTexId, Texture2D.blackTexture);
            Publish(TerrainOriginId, new Vector4(p.x, p.y, p.z, 0f));
            Publish(TerrainSizeId, new Vector4(1f, 0f, 1f, 2f));
            return;
        }

        TerrainData data = terrain.terrainData;
        heightTex = FogHeightmap.Bake(data, "GroundFogHeight");

        Vector3 origin = terrain.GetPosition();
        Vector3 size = data.size;
        Publish(FogHeightTexId, heightTex);
        Publish(TerrainOriginId, origin);
        Publish(TerrainSizeId, new Vector4(size.x, size.y, size.z, data.heightmapResolution));
    }

    // To the shells' property block and as a global for the volume version.
    void Publish(int id, Texture value)
    {
        props.SetTexture(id, value);
        Shader.SetGlobalTexture(id, value);
    }

    void Publish(int id, Vector4 value)
    {
        props.SetVector(id, value);
        Shader.SetGlobalVector(id, value);
    }

    void Publish(int id, float value)
    {
        props.SetFloat(id, value);
        Shader.SetGlobalFloat(id, value);
    }

    static Mesh BuildGrid(int n)
    {
        int row = n + 1;
        var vertices = new Vector3[row * row];
        var indices = new int[n * n * 6];

        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = new Vector3((i % row) / (float)n, 0f, (i / row) / (float)n);

        for (int q = 0; q < n * n; q++)
        {
            int v = (q / n) * row + q % n;
            int t = q * 6;
            indices[t] = v;
            indices[t + 1] = v + row;
            indices[t + 2] = v + 1;
            indices[t + 3] = v + 1;
            indices[t + 4] = v + row;
            indices[t + 5] = v + row + 1;
        }

        var mesh = new Mesh { name = "GroundFogGrid", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetIndices(indices, MeshTopology.Triangles, 0);
        return mesh;
    }

    static RenderTexture BuildDensityTexture(int res)
    {
        var rt = new RenderTexture(res, res, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
        {
            name = "GroundFogDensity",
            enableRandomWrite = true,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        rt.Create();
        return rt;
    }

    void ReleaseResources()
    {
        if (densityTex != null) densityTex.Release();
        DestroyOwned(densityTex);
        DestroyOwned(heightTex);
        DestroyOwned(grid);
        densityTex = null;
        heightTex = null;
        grid = null;
        dirty = true;
    }

    static void DestroyOwned(Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Destroy(owned);
        else DestroyImmediate(owned);
    }
}
