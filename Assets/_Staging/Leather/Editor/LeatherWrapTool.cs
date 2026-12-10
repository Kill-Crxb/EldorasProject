using UnityEditor;
using UnityEngine;

// Tools → Leather → Fit Wrap To Handle
// Crab/LeatherWrap winds its strap around an axis through a centre, both in the mesh's object space, and those are
// the handle's own. For each selected object, every material slot on Crab/LeatherWrap gets them from that slot's
// sub-mesh bounds: the axis is the bounds' longest side, the centre their middle, and Wraps per Unit is set so the
// handle carries `Wraps` turns. The material is shared, so one leather material per handle shape.

public static class LeatherWrapTool
{
    public const string ShaderName = "Crab/LeatherWrap";
    private const int Wraps = 10;

    [MenuItem("Tools/Leather/Fit Wrap To Handle")]
    private static void FitSelected()
    {
        int fitted = 0;
        foreach (GameObject selected in Selection.gameObjects)
            fitted += FitRenderers(selected);

        if (fitted == 0) Debug.LogError("[LeatherWrapTool] Select an object with a Crab/LeatherWrap material on a mesh slot.");
        AssetDatabase.SaveAssets();
    }

    private static int FitRenderers(GameObject root)
    {
        int fitted = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = MeshOf(renderer);
            if (mesh == null) continue;

            Material[] materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length && slot < mesh.subMeshCount; slot++)
            {
                if (materials[slot] == null || materials[slot].shader.name != ShaderName) continue;
                Fit(materials[slot], mesh, slot, Wraps);
                fitted++;
            }
        }
        return fitted;
    }

    public static Material LoadOrCreate(string path)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[LeatherWrapTool] {ShaderName} not found; check _Staging/Leather/CrabLeatherWrap.shader compiles.");
            return null;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static Mesh MeshOf(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        return filter != null ? filter.sharedMesh : null;
    }

    public static void Fit(Material material, Mesh mesh, int subMesh, int wraps)
    {
        Bounds bounds = mesh.GetSubMesh(subMesh).bounds;
        Vector3 size = bounds.size;
        Vector3 axis = Vector3.forward;
        if (size.x >= size.y && size.x >= size.z) axis = Vector3.right;
        else if (size.y >= size.z) axis = Vector3.up;

        float length = Vector3.Dot(size, axis);
        if (length <= 0f)
        {
            Debug.LogError($"[LeatherWrapTool] Slot {subMesh} of {mesh.name} has no size.", material);
            return;
        }

        Undo.RecordObject(material, "Fit leather wrap");
        material.SetVector("_WrapAxis", axis);
        material.SetVector("_WrapCentre", bounds.center);
        material.SetFloat("_WrapDensity", wraps / length);
        EditorUtility.SetDirty(material);
        Debug.Log($"[LeatherWrapTool] {material.name} fitted to {mesh.name} slot {subMesh}: axis {axis}, {length:0.###} long, {wraps} wraps.", material);
    }
}
