using CrabSystem;
using UnityEngine;
using UnityEngine.Rendering;

// Ground fog test rig (staging). A compute pass writes a 2D density field around
// the follow target, then one grid mesh is drawn as instanced shells that hug
// the terrain (Crab/GroundFog). Look tuning lives on the material; this
// component owns the grid, the baked heightmap, the density texture and the draws.
// Draws are issued per camera from beginCameraRendering so the fog also shows
// in the Scene view outside play mode.
[ExecuteAlways]
public class GroundFogRenderer : MonoBehaviour
{
    [SerializeField] Material fogMaterial;
    [SerializeField] ComputeShader densityCompute;
    [SerializeField] Terrain terrain;
    [SerializeField] Transform follow;
    [SerializeField, Min(8f)] float extent = 120f;
    [SerializeField, Range(16, 254)] int gridResolution = 128;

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
        RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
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
        props.SetVector(FogCentreId, centreAndExtent);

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
        props.SetTexture(FogDensityTexId, densityTex);
        BakeHeightmap();
        dirty = false;
    }

    void BakeHeightmap()
    {
        if (terrain == null)
        {
            // No terrain: flat fog at this object's height.
            Vector3 p = transform.position;
            props.SetTexture(FogHeightTexId, Texture2D.blackTexture);
            props.SetVector(TerrainOriginId, new Vector4(p.x, p.y, p.z, 0f));
            props.SetVector(TerrainSizeId, new Vector4(1f, 0f, 1f, 2f));
            return;
        }

        // Baked from GetHeights (0..1 of size.y) rather than heightmapTexture,
        // which stores heights at half range.
        TerrainData data = terrain.terrainData;
        int res = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, res, res);
        var flat = new float[res * res];
        System.Buffer.BlockCopy(heights, 0, flat, 0, flat.Length * sizeof(float));

        heightTex = new Texture2D(res, res, TextureFormat.RFloat, false, true)
        {
            name = "GroundFogHeight",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        heightTex.SetPixelData(flat, 0);
        heightTex.Apply(false, true);

        Vector3 origin = terrain.GetPosition();
        Vector3 size = data.size;
        props.SetTexture(FogHeightTexId, heightTex);
        props.SetVector(TerrainOriginId, origin);
        props.SetVector(TerrainSizeId, new Vector4(size.x, size.y, size.z, res));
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
