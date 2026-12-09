using UnityEngine;
using UnityEngine.Rendering;

// Publishes what the volume fog (Crab/VolumeFog, drawn by VolumeFogFeature) needs from the
// scene: the terrain heightmap the fog hugs and a tiling 3D noise baked once on the GPU. One per
// scene; while none runs the feature skips the fog. Look tuning lives on the fog material.
// Right-click Rebake after terrain edits.
[ExecuteAlways]
public class VolumeFogField : MonoBehaviour
{
    [Tooltip("Empty: flat fog at this object's height.")]
    [SerializeField] Terrain terrain;
    [SerializeField] ComputeShader noiseCompute;
    [SerializeField, Range(32, 256)] int noiseResolution = 128;
    [Tooltip("Lattice cells across one tile for the shape's first octave. More = more, smaller billows per tile.")]
    [SerializeField, Range(1, 16)] int shapeCells = 4;
    [SerializeField, Range(1, 32)] int detailCells = 8;

    const int ThreadGroupSize = 8;

    static readonly int ResultId = Shader.PropertyToID("_Result");
    static readonly int ResId = Shader.PropertyToID("_Res");
    static readonly int ShapeCellsId = Shader.PropertyToID("_ShapeCells");
    static readonly int DetailCellsId = Shader.PropertyToID("_DetailCells");
    static readonly int NoiseTexId = Shader.PropertyToID("_VFogNoiseTex");
    static readonly int HeightTexId = Shader.PropertyToID("_VFogHeightTex");
    static readonly int TerrainOriginId = Shader.PropertyToID("_VFogTerrainOrigin");
    static readonly int TerrainSizeId = Shader.PropertyToID("_VFogTerrainSize");

    RenderTexture noiseTex;
    Texture2D heightTex;
    bool dirty = true;

    void OnEnable()
    {
        dirty = true;
        FogSources.Live++;
        RenderPipelineManager.beginContextRendering += HandleBeginContext;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= HandleBeginContext;
        Release();
        FogSources.Live--;
    }

    void OnValidate()
    {
        dirty = true;
    }

    [ContextMenu("Rebake")]
    void Rebake()
    {
        dirty = true;
    }

    void HandleBeginContext(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
    {
        if (!dirty) return;
        if (noiseCompute == null)
        {
            Debug.LogError("VolumeFogField has no noise compute.", this);
            dirty = false;
            return;
        }

        Release();
        BakeNoise();
        PublishTerrain();
        dirty = false;
    }

    void BakeNoise()
    {
        noiseTex = new RenderTexture(noiseResolution, noiseResolution, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
        {
            name = "VolumeFogNoise",
            dimension = TextureDimension.Tex3D,
            volumeDepth = noiseResolution,
            enableRandomWrite = true,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        noiseTex.Create();

        noiseCompute.SetTexture(0, ResultId, noiseTex);
        noiseCompute.SetInt(ResId, noiseResolution);
        noiseCompute.SetInt(ShapeCellsId, shapeCells);
        noiseCompute.SetInt(DetailCellsId, detailCells);
        int groups = Mathf.CeilToInt(noiseResolution / (float)ThreadGroupSize);
        noiseCompute.Dispatch(0, groups, groups, groups);

        Shader.SetGlobalTexture(NoiseTexId, noiseTex);
    }

    void PublishTerrain()
    {
        Texture tex = Texture2D.blackTexture;
        Vector3 origin = transform.position;
        var size = new Vector4(1f, 0f, 1f, 2f);

        if (terrain != null)
        {
            TerrainData data = terrain.terrainData;
            heightTex = FogHeightmap.Bake(data, "VolumeFogHeight");
            tex = heightTex;
            origin = terrain.GetPosition();
            size = new Vector4(data.size.x, data.size.y, data.size.z, data.heightmapResolution);
        }

        Shader.SetGlobalTexture(HeightTexId, tex);
        Shader.SetGlobalVector(TerrainOriginId, origin);
        Shader.SetGlobalVector(TerrainSizeId, size);
    }

    void Release()
    {
        if (noiseTex != null) noiseTex.Release();
        CoreUtils.Destroy(noiseTex);
        CoreUtils.Destroy(heightTex);
        noiseTex = null;
        heightTex = null;
    }
}
