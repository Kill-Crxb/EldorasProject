using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Converts Built-in Standard-family materials (the Ida Faber packs) to Crab/FlatToon in place,
// so prefabs keep their material references. Base map, colour, tiling, emission, cutout and
// double-sided culling carry over. Normal, occlusion and metallic maps are dropped on purpose:
// no normal maps on characters. Fade (hair cards) becomes alpha clip. Transparent materials are
// listed for Sheer Layer, because FlatToonGUI sets the sheer blend state as a group.
public class FlatToonConverter : EditorWindow
{
    const string ToonShaderName = "Crab/FlatToon";
    const int ModeCutout = 1;
    const int ModeFade = 2;
    const int ModeTransparent = 3;

    DefaultAsset folder;
    Material template;
    float fadeCutoff = 0.5f;

    [MenuItem("Tools/Toon/Convert Folder To FlatToon")]
    static void Open() => GetWindow<FlatToonConverter>("FlatToon Converter");

    void OnGUI()
    {
        folder = (DefaultAsset)EditorGUILayout.ObjectField("Folder", folder, typeof(DefaultAsset), false);
        template = (Material)EditorGUILayout.ObjectField("Template (optional)", template, typeof(Material), false);
        fadeCutoff = EditorGUILayout.Slider("Fade To Clip Cutoff", fadeCutoff, 0f, 1f);

        GUI.enabled = folder != null;
        if (GUILayout.Button("Convert")) ConvertFolder();
        GUI.enabled = true;
    }

    void ConvertFolder()
    {
        var shader = Shader.Find(ToonShaderName);
        if (shader == null) { Debug.LogError($"FlatToonConverter: {ToonShaderName} not found"); return; }
        if (template != null && template.shader != shader) { Debug.LogError("FlatToonConverter: template is not FlatToon", template); return; }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { AssetDatabase.GetAssetPath(folder) });
        var sheer = new StringBuilder();
        int converted = 0;

        foreach (string guid in guids)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (!mat.HasProperty("_Mode")) continue;
            if (Mathf.RoundToInt(mat.GetFloat("_Mode")) == ModeTransparent) sheer.AppendLine(mat.name);
            Convert(mat, shader);
            converted++;
        }

        AssetDatabase.SaveAssets();
        string sheerNote = sheer.Length > 0 ? "\n\nTick Sheer Layer on:\n" + sheer : "";
        EditorUtility.DisplayDialog("FlatToon Converter", $"Converted {converted} materials.{sheerNote}", "OK");
    }

    void Convert(Material mat, Shader shader)
    {
        Texture baseMap = mat.GetTexture("_MainTex");
        Vector2 scale = mat.GetTextureScale("_MainTex");
        Vector2 offset = mat.GetTextureOffset("_MainTex");
        Color color = mat.GetColor("_Color");
        Texture emissionMap = mat.GetTexture("_EmissionMap");
        Color emissionColor = mat.GetColor("_EmissionColor");
        bool emissive = mat.IsKeywordEnabled("_EMISSION");
        int mode = Mathf.RoundToInt(mat.GetFloat("_Mode"));
        bool clip = mode == ModeCutout || mode == ModeFade;
        float cutoff = mode == ModeFade ? fadeCutoff : mat.GetFloat("_Cutoff");
        bool doubleSided = mat.shader.name.Contains("Double Sided") || mat.shader.name.EndsWith(" DS");

        Undo.RecordObject(mat, "Convert To FlatToon");
        mat.shader = shader;
        if (template != null) mat.CopyPropertiesFromMaterial(template);
        if (template == null) mat.shaderKeywords = new string[0];

        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTextureScale("_BaseMap", scale);
        mat.SetTextureOffset("_BaseMap", offset);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Cull", (float)(doubleSided ? CullMode.Off : CullMode.Back));

        mat.SetFloat("_Cutoff", cutoff);
        mat.SetFloat("_AlphaClip", clip ? 1f : 0f);
        mat.SetKeyword(new LocalKeyword(shader, "_ALPHATEST_ON"), clip);
        mat.renderQueue = clip ? (int)RenderQueue.AlphaTest : -1;

        mat.SetTexture("_EmissionMap", emissionMap);
        mat.SetColor("_EmissionColor", emissionColor);
        mat.SetFloat("_UseEmission", emissive ? 1f : 0f);
        mat.SetKeyword(new LocalKeyword(shader, "_EMISSION"), emissive);

        EditorUtility.SetDirty(mat);
    }
}
