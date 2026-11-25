using UnityEngine;
using UnityEngine.Rendering;
using CrabSystem;

// Ribbon behind the equipped weapon during a melee move's strike window. Design: claude/Weapon_Trail_Build.md.
//
// Each frame the weapon's VFX_Base and VFX_Tip points are sampled, newest first, and a strip mesh is built
// through them. Samples age in move frames and stop ageing during hit-stop, so the trail freezes with the clip.
//
// Samples are stored relative to a pivot (the shoulder) and the gaps between them are filled as arcs around
// it: direction slerped, distance lerped. Procedural snap holds the pose for several frames and then jumps,
// so a swing arrives as a few far-apart samples; joining those with straight lines, or a spline through so
// few points, draws chords across what was really a rotation. The fill is spaced by angle, so a wide sweep
// gets more points than a short one.
//
// Everything is kept in the entity root's space and drawn with the root's matrix, so the trail travels with
// the body: a root-motion lunge carries the arc forward instead of leaving it behind in the world, where it
// reads as a backward swing. The speed gate measures in the same space, so the lunge itself never counts.
//
// The window comes from the move's own phase and baked frames (no clip events; the six-event set stays as
// it is), so it plays the same on every combatant and every client. Pure presentation: writes no state.
// Drawn with Graphics.RenderMesh, so there is no extra GameObject to keep in step with the root.
public class WeaponTrail : MonoBehaviour, IBrainModule
{
    private const float FramesPerSecond = 60f;

    private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int CoreWidthId = Shader.PropertyToID("_CoreWidth");
    private static readonly int TaperId = Shader.PropertyToID("_Taper");
    private static readonly int BaseCutId = Shader.PropertyToID("_BaseCut");

    private struct Sample
    {
        public Vector3 pivot;
        public Vector3 baseOffset;
        public Vector3 tipOffset;
        public float age;
    }

    [SerializeField] private bool isEnabled = true;
    [Tooltip("Equipment slot whose visual leaves the trail.")]
    [IdRef(IdKind.EquipmentSlot)] [SerializeField] private string weaponSlotId = "mainwep";
    [Tooltip("Used when the weapon's WeaponPoints names no profile.")]
    [SerializeField] private WeaponTrailProfile defaultProfile;
    [Tooltip("Humanoid bone the gaps between samples arc around. A non-humanoid wielder arcs around VFX_Base.")]
    [SerializeField] private HumanBodyBones pivotBone = HumanBodyBones.RightUpperArm;

    public bool IsEnabled
    {
        get => isEnabled;
        set => isEnabled = value;
    }

    private ControllerBrain brain;
    private AbilitySystem abilities;
    private ModelModule model;

    private Transform weapon;
    private Transform basePoint;
    private Transform tipPoint;
    private Transform pivot;
    private Transform space;
    private WeaponTrailProfile profile;

    private Sample[] samples = new Sample[0];
    private int count;
    private Vector3 lastTip;
    private bool hasLastTip;

    private Mesh mesh;
    private Vector3[] vertices;
    private Vector2[] uvs;
    private int[] indices;
    private MaterialPropertyBlock block;
    private RenderParams renderParams;

    public void Initialize(ControllerBrain controllerBrain)
    {
        brain = controllerBrain;
        block = new MaterialPropertyBlock();
        mesh = new Mesh { name = "WeaponTrail" };
        mesh.MarkDynamic();
    }

    public void LateInitialize()
    {
        abilities = brain.Abilities;
        model = brain.Model;
        space = brain.EntityRoot != null ? brain.EntityRoot : transform;
        if (abilities != null && model != null) return;

        isEnabled = false;
        Debug.LogError($"[WeaponTrail] {brain.EntityName} needs an AbilitySystem and a ModelModule.", this);
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    // Equipping and model swaps both replace the visual, so the points follow whatever is in the slot now.
    // A dictionary read per frame; the component search only runs when the visual changes.
    public void UpdateModule()
    {
        Transform current = model.GetEquippedVisual(weaponSlotId);
        if (current == weapon) return;

        weapon = current;
        Resolve();
    }

    // Sampling waits for LateUpdate: the Animator and the rig constraints have posed the blade by then.
    private void LateUpdate()
    {
        if (!isEnabled || tipPoint == null) return;

        float frames = abilities.IsHitStopped ? 0f : Time.deltaTime * FramesPerSecond;
        Age(frames);
        if (frames > 0f) Emit();
        Draw();
    }

    private void Resolve()
    {
        count = 0;
        hasLastTip = false;
        basePoint = null;
        tipPoint = null;

        WeaponPoints points = weapon != null ? weapon.GetComponentInChildren<WeaponPoints>(true) : null;
        if (points == null) return;

        profile = points.trail != null ? points.trail : defaultProfile;
        if (points.vfxBase == null || points.vfxTip == null || profile == null || profile.material == null)
        {
            Debug.LogError($"[WeaponTrail] {points.name} needs VFX_Base, VFX_Tip and a trail profile with a material.", points);
            return;
        }

        basePoint = points.vfxBase;
        tipPoint = points.vfxTip;
        Animator animator = brain.EntityAnimator;
        Transform bone = animator != null && animator.isHuman ? animator.GetBoneTransform(pivotBone) : null;
        pivot = bone != null ? bone : basePoint;
        Allocate();
        ApplyLook();
    }

    private void Allocate()
    {
        int points = (profile.maxSamples - 1) * profile.maxPointsPerGap + 1;
        if (samples.Length != profile.maxSamples) samples = new Sample[profile.maxSamples];
        if (vertices != null && vertices.Length == points * 2) return;

        vertices = new Vector3[points * 2];
        uvs = new Vector2[points * 2];
        indices = new int[(points - 1) * 6];

        for (int i = 0; i < points - 1; i++)
        {
            int v = i * 2;
            int t = i * 6;
            indices[t] = v;
            indices[t + 1] = v + 1;
            indices[t + 2] = v + 2;
            indices[t + 3] = v + 1;
            indices[t + 4] = v + 3;
            indices[t + 5] = v + 2;
        }
    }

    private void ApplyLook()
    {
        block.SetColor(ColorId, profile.color);
        block.SetColor(CoreColorId, profile.coreColor);
        block.SetFloat(CoreWidthId, profile.coreWidth);
        block.SetFloat(TaperId, profile.taper);
        block.SetFloat(BaseCutId, profile.baseCut);

        renderParams = new RenderParams(profile.material)
        {
            matProps = block,
            layer = gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
    }

    private void Age(float frames)
    {
        for (int i = 0; i < count; i++) samples[i].age += frames;
        while (count > 0 && samples[count - 1].age >= profile.lifetimeFrames) count--;
    }

    private void Emit()
    {
        Vector3 tip = space.InverseTransformPoint(tipPoint.position);
        float speed = hasLastTip ? (tip - lastTip).magnitude / Time.deltaTime : 0f;
        lastTip = tip;
        hasLastTip = true;

        if (speed < profile.minTipSpeed) return;
        if (!InStrikeWindow()) return;

        Push(tip);
    }

    // Lead frames before the first Strike to lag frames after the last, in the move's baked frames.
    private bool InStrikeWindow()
    {
        MovePhase phase = abilities.CurrentPhase;
        if (phase == MovePhase.None) return false;

        AbilityDefinition move = abilities.CurrentAbility;
        if (move == null) return false;

        // An unbaked move has nothing to measure against, so its Active phase is the whole window.
        MoveFrames frames = move.frames;
        if (frames.active <= 0) return phase == MovePhase.Active;

        int frame = abilities.CurrentMoveFrame;
        int from = frames.startup - profile.leadFrames;
        int to = frames.startup + frames.active + profile.lagFrames;
        return frame >= from && frame <= to;
    }

    private void Push(Vector3 tip)
    {
        int last = Mathf.Min(count, samples.Length - 1);
        for (int i = last; i > 0; i--) samples[i] = samples[i - 1];

        Vector3 centre = space.InverseTransformPoint(pivot.position);
        Vector3 basePosition = space.InverseTransformPoint(basePoint.position);
        samples[0] = new Sample { pivot = centre, baseOffset = basePosition - centre, tipOffset = tip - centre, age = 0f };
        count = Mathf.Min(count + 1, samples.Length);
    }

    private void Draw()
    {
        if (count < 2) return;

        int points = BuildStrip();
        mesh.Clear();
        mesh.SetVertices(vertices, 0, points * 2);
        mesh.SetUVs(0, uvs, 0, points * 2);
        mesh.SetIndices(indices, 0, (points - 1) * 6, MeshTopology.Triangles, 0);
        Graphics.RenderMesh(renderParams, mesh, 0, space.localToWorldMatrix);
    }

    private int BuildStrip()
    {
        int written = 0;

        for (int i = 0; i < count - 1; i++)
        {
            int steps = ArcSteps(samples[i], samples[i + 1]);
            for (int s = 0; s < steps; s++) WritePoint(written++, samples[i], samples[i + 1], s / (float)steps);
        }

        WritePoint(written++, samples[count - 1], samples[count - 1], 0f);
        return written;
    }

    private int ArcSteps(Sample from, Sample to)
    {
        float degrees = Vector3.Angle(from.tipOffset, to.tipOffset);
        return Mathf.Clamp(Mathf.CeilToInt(degrees / profile.degreesPerPoint), 1, profile.maxPointsPerGap);
    }

    // Vector3.Slerp turns the direction by angle and lerps the length, which is the arc around the pivot.
    // uv.x is age (0 fresh, 1 gone), uv.y runs base (0) to tip (1); the shader cuts the shape from them.
    private void WritePoint(int point, Sample from, Sample to, float t)
    {
        Vector3 centre = Vector3.Lerp(from.pivot, to.pivot, t);
        float age = Mathf.Clamp01(Mathf.Lerp(from.age, to.age, t) / profile.lifetimeFrames);
        int v = point * 2;
        vertices[v] = centre + Vector3.Slerp(from.baseOffset, to.baseOffset, t);
        vertices[v + 1] = centre + Vector3.Slerp(from.tipOffset, to.tipOffset, t);
        uvs[v] = new Vector2(age, 0f);
        uvs[v + 1] = new Vector2(age, 1f);
    }
}
