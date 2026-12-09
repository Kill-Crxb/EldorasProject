using System.Collections.Generic;
using CrabSystem;
using UnityEngine;

// StealthFade (staging, Stealth_Build.md)
//
// Attach to: a child of the character's brain, beside StealthSystem.
//
// Presentation only: dithers the character away by how hidden it is from the local player, through _Fade (4x4
// ordered dither; Crab/FlatToon Skin Layers in every pass, so the shadow thins with the body, and the face atlas in
// the same pattern), and blends it toward the background through _Chameleon (lit pass only, needs ChameleonFeature).
// Fade floors of 1 give camo with no dither. Renderers with no _Fade material are skipped.
//
// Written into each renderer's own property block like FlashBlocks, so the hair tint and hit flash survive, and a block
// survives ModelAppearance rewriting sharedMaterials. Rewritten every frame while faded, because a flash releasing a
// renderer it found blockless clears the whole block. At fade 1 the blocks this put on are cleared again so the
// renderers rejoin the SRP Batcher. Renderers are gathered at start and after a model or equipment change, never per
// frame.

public class StealthFade : MonoBehaviour, IBrainModule
{
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int ChameleonId = Shader.PropertyToID("_Chameleon");

    private readonly List<Renderer> found = new List<Renderer>();
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly HashSet<Renderer> hadBlock = new HashSet<Renderer>();
    private MaterialPropertyBlock block;
    private ControllerBrain brain;
    private StealthSystem stealth;
    private ModelModule model;
    private EquipmentSystem equipment;
    private bool faded;
    private bool dirty = true;
    private bool subscribed;

    public bool IsEnabled { get; set; } = true;

    public void Initialize(ControllerBrain controllerBrain)
    {
        brain = controllerBrain;
        stealth = brain.GetModule<StealthSystem>();
        model = brain.GetModule<ModelModule>();
        equipment = brain.GetModule<EquipmentSystem>();
        block = new MaterialPropertyBlock();

        if (stealth == null) Debug.LogError($"[StealthFade] {brain.name} has no StealthSystem.", this);
        Subscribe();
    }

    public void UpdateModule()
    {
        if (stealth == null || stealth.Profile == null) return;

        // Your own character against Preparation 0 with the self values, so you always see yourself; anyone else
        // against the local player's Preparation, so a perceptive viewer sees them more solid.
        StealthProfile profile = stealth.Profile;
        StealthSystem viewer = StealthSystem.Local;
        bool self = viewer == null || viewer == stealth;
        float hidden = stealth.HiddenFrom(self ? 0f : viewer.Perception);

        if (hidden <= 0f)
        {
            Release();
            return;
        }

        if (dirty) Gather();

        if (!faded) FlashBlocks.Remember(renderers, hadBlock);
        faded = true;

        float fade = Mathf.Lerp(1f, self ? profile.selfFadeFloor : profile.otherFadeFloor, hidden);
        float chameleon = hidden * (self ? profile.selfChameleon : profile.otherChameleon);
        FlashBlocks.Write(renderers, block, FadeId, fade);
        FlashBlocks.Write(renderers, block, ChameleonId, chameleon);
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Release();
        Unsubscribe();
    }

    // Blocks this module added are cleared; a renderer that had one already keeps it, fade back at 1, chameleon at 0.
    private void Release()
    {
        if (!faded) return;
        faded = false;

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;

            if (!hadBlock.Contains(r))
            {
                r.SetPropertyBlock(null);
                continue;
            }

            r.GetPropertyBlock(block);
            block.SetFloat(FadeId, 1f);
            block.SetFloat(ChameleonId, 0f);
            r.SetPropertyBlock(block);
        }
        hadBlock.Clear();
    }

    // A swap mid-fade: let go of the old renderers first so none keeps a stale block.
    private void Gather()
    {
        Release();
        dirty = false;

        // The model is a sibling of the brain's object, so search from the entity root.
        Transform root = brain.EntityRoot != null ? brain.EntityRoot : brain.transform;
        root.GetComponentsInChildren(true, found);
        renderers.Clear();
        foreach (Renderer r in found)
        {
            if (HasFade(r)) renderers.Add(r);
        }
    }

    private static bool HasFade(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
        {
            if (m != null && m.HasProperty(FadeId)) return true;
        }
        return false;
    }

    private void Subscribe()
    {
        if (subscribed || brain == null) return;
        subscribed = true;

        if (model != null) model.OnModelChanged += HandleModelChanged;
        if (equipment != null) equipment.OnEquipmentVisual += HandleEquipmentVisual;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        subscribed = false;

        if (model != null) model.OnModelChanged -= HandleModelChanged;
        if (equipment != null) equipment.OnEquipmentVisual -= HandleEquipmentVisual;
    }

    private void HandleModelChanged(string modelId)
    {
        dirty = true;
    }

    private void HandleEquipmentVisual(EquipmentSlotDefinition slot, ItemInstance item)
    {
        dirty = true;
    }
}
