using System.Collections.Generic;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEngine;

// Tools > Crab > VFX > Build Explosions Bay. The explosion look rework on the elemental kit: a 2x2 "Explosions" Bay
// with six signed stands, three per row, each an ElementFX looping one explosion from ElementDesigns.Explosion on
// smooth timing. Materials go with the elemental ones (M_EFX_Explosion_<key>, made once, tuning kept); the art is the
// elemental art. Re-running rebuilds the stands. The old sphere-rig "Explosion" Bay is left as it is, to compare.
// New Bays go on the free 2x2 spot nearest the Zoo layout's aim; then Dashboard > Play > Facility > Apply.

public static class ExplosionShellBayBuilder
{
    private const string LayoutPath = "Assets/Database/Facility/FacilityLayout_Zoo.asset";
    private const string GroupName = "ExplosionStands";
    private const float SignSize = 2.1f;
    private const float SignWidth = 11f;
    private static readonly Color SignColour = new Color(0.15f, 0.15f, 0.15f);
    private static readonly float[] Columns = { 7f, 20f, 33f };
    private static readonly float[] Rows = { 12f, 30f };

    [MenuItem("Tools/Crab/VFX/Build Explosions Bay")]
    public static void Build()
    {
        FacilityLayout layout = AssetDatabase.LoadAssetAtPath<FacilityLayout>(LayoutPath);
        if (layout == null)
        {
            Debug.LogError($"[ExplosionShellBayBuilder] No FacilityLayout at {LayoutPath}.");
            return;
        }
        if (Shader.Find("Crab/ElementFX") == null)
        {
            Debug.LogError("[ExplosionShellBayBuilder] No shader Crab/ElementFX. Check the Console for its compile errors.");
            return;
        }

        ElementArt.Begin(false);
        ElementMaterials.Begin(false);
        ElementPalette palette = ElementDesigns.Boom;

        BayDefinition bay = FacilityStarterBuilder.CreateBay(new FacilityStarterBuilder.BaySpec
        {
            name = "Explosions",
            tests = "Explosions as particle shells on the elemental kit: toon fire balls, dark smoke, flash, sparks and rings. Six takes, smooth timing.",
            span = new Vector2Int(2, 2),
            depth = 3,
            ramp = true,
            colour = new Color(0.82f, 0.6f, 0.48f)
        }, layout);

        string path = AssetDatabase.GetAssetPath(bay.prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        Transform contents = root.GetComponent<Bay>().Contents;
        Transform old = contents.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject(GroupName).transform;
        group.SetParent(contents, false);
        float floor = layout.floorHeight;

        ElementDesigns.Design[] designs = ElementDesigns.ExplosionDesigns;
        for (int i = 0; i < designs.Length; i++)
        {
            ElementDesigns.Design design = designs[i];
            var at = new Vector3(Columns[i % Columns.Length], floor, Rows[i / Columns.Length]);
            Sign($"<b>{i + 1}  {design.title}</b>\n{design.sign}", group, new Vector3(at.x, floor + 1.2f, at.z - 7f));
            var fx = new Fx(group, $"Explosion_{design.title.Replace(" ", "")}", palette, at);
            design.build(fx);
            fx.Commit();
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        bool placed = Place(bay, layout);
        AssetDatabase.SaveAssets();
        Debug.Log(placed
            ? "[ExplosionShellBayBuilder] Done. Press Apply (or Rebuild All) in Dashboard > Play > Facility, then Play."
            : "[ExplosionShellBayBuilder] Built, but no free 2x2 spot on the Zoo layout: place the Explosions Bay by hand.");
    }

    private static void Sign(string text, Transform parent, Vector3 localPosition)
    {
        var sign = new GameObject("Sign").AddComponent<TextMeshPro>();
        sign.transform.SetParent(parent, false);
        sign.transform.localPosition = localPosition;
        sign.rectTransform.sizeDelta = new Vector2(SignWidth, 1f);
        sign.fontSize = SignSize;
        sign.color = SignColour;
        sign.alignment = TextAlignmentOptions.Center;
        sign.text = text;
    }

    // On the free spot nearest the layout's aim (FacilityEdits.PlaceFree). Already placed or shelved: left alone.
    private static bool Place(BayDefinition bay, FacilityLayout layout) => FacilityEdits.PlaceFree(bay, layout);
}
