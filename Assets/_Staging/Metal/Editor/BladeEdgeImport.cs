using CrabSystem;
using UnityEditor;
using UnityEngine;

// Every imported model with a blade gets its edge grind data at import (BladeEdgeBake.Write), so Crab/MetalStylised's
// Honed band (signed off 15 Dec, on by default) shows on every blade with no per-model step. A blade is a mesh slot
// whose material is named blade (Blender's slot name, as ItemLook reads roles), also when the importer has remapped
// that slot to another material: the remap's source name is checked too. Models without a blade are left as they are.
//
// Adding or changing this (or its version) makes Unity reimport every model once.

public class BladeEdgeImport : AssetPostprocessor
{
    private const uint Version = 1;

    public override uint GetVersion() => Version;

    private void OnPostprocessModel(GameObject root)
    {
        var importer = assetImporter as ModelImporter;
        int baked = 0;

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;

            int slot = BladeSlot(renderer, mesh, importer);
            if (slot >= 0 && BladeEdgeBake.Write(mesh, slot)) baked++;
        }

        if (baked > 0) Debug.Log($"[BladeEdgeImport] Edge grind baked on {baked} blade mesh(es) in {assetPath}.");
    }

    private static int BladeSlot(Renderer renderer, Mesh mesh, ModelImporter importer)
    {
        Material[] materials = renderer.sharedMaterials;
        for (int slot = 0; slot < materials.Length && slot < mesh.subMeshCount; slot++)
        {
            if (materials[slot] == null) continue;
            if (ItemLook.RoleOf(renderer, slot, materials[slot]) == BladeEdgeBake.BladeRole) return slot;
            if (importer != null && ItemLook.Clean(RemappedFrom(importer, materials[slot])) == BladeEdgeBake.BladeRole) return slot;
        }
        return -1;
    }

    // The model's own name for a slot that the importer remapped to an outside material; empty when not remapped.
    private static string RemappedFrom(ModelImporter importer, Material material)
    {
        foreach (var pair in importer.GetExternalObjectMap())
            if (pair.Key.type == typeof(Material) && pair.Value == material) return pair.Key.name;
        return "";
    }
}
