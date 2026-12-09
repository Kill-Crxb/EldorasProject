using UnityEngine;
using UnityEngine.Rendering;
using CrabSystem;

// Ribbon behind the equipped weapon during a melee move's strike window. Design: claude/Weapon_Trail_Build.md.
//
// Each frame the weapon's VFX_Base and VFX_Tip points are sampled, newest first, and a strip mesh is built
// through them. Samples age in move frames and stop ageing during hit-stop, so the trail freezes with the clip.
//
// Snap holds the body, hand and blade included, for several frames and then jumps, so the blade on screen only
// visits a few points of a swing. The trail is sampled from the clip's live hand instead (ProceduralPoseModule
// reports how far snap has pulled the hand from it), so it follows the real path every frame with nothing guessed.
// Samples taken since the last snap key are not drawn yet: the ribbon ends on the blade you see rather than running
// ahead of it, and catches up with the true path at each key. Gaps between samples are smoothed with Catmull-Rom.
// A character without snap running (no module, mirror NPCs) samples its blade as it is.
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
        public Vector3 basePosition;
        public Vector3 tipPosition;
        public float age;
    }

    [SerializeField] private bool isEnabled = true;
    [Tooltip("Equipment slot whose visual leaves the trail.")]
    [IdRef(IdKind.EquipmentSlot)] [SerializeField] private string weaponSlotId = "mainwep";
    [Tooltip("Used when the weapon's WeaponPoints names no profile.")]
    [SerializeField] private WeaponTrailProfile defaultProfile;
    [Tooltip("Hand holding the weapon. The trail follows the clip's motion of this bone under snap's held pose.")]
    [SerializeField] private HumanBodyBones handBone = HumanBodyBones.RightHand;

    public bool IsEnabled
    {
        get => isEnabled;
        set => isEnabled = value;
    }

    private ControllerBrain brain;
    private AbilitySystem abilities;
    private ModelModule model;
    private ProceduralPoseModule pose;

    private Transform weapon;
    private Transform basePoint;
    private Transform tipPoint;
    private Transform hand;
    private Transform space;
    private WeaponTrailProfile profile;

    private Sample[] samples = new Sample[0];
    private int count;
    private int hidden;
    private Vector3 lastTip;
    private bool hasLastTip;
    private float lastEvaluations = -1f;
    private float lastKeys = -1f;
    private Vector3 snapMove;
    private Quaternion snapTurn = Quaternion.identity;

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
        pose = brain.GetModule<ProceduralPoseModule>();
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

    // Sampling waits for LateUpdate: the Animator, snap and the rig constraints have posed the blade by then.
    private void LateUpdate()
    {
        if (!isEnabled || tipPoint == null) return;

        // Snap is read every frame, hit-stop included: the key it forces when a freeze starts shows the impact pose.
        bool keyed = ReadSnap();
        if (keyed) hidden = 0;

        float frames = abilities.IsHitStopped ? 0f : Time.deltaTime * FramesPerSecond;
        Age(frames);
        if (frames > 0f) Emit(keyed);
        Draw();
    }

    private void Resolve()
    {
        count = 0;
        hidden = 0;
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
        hand = animator != null && animator.isHuman ? animator.GetBoneTransform(handBone) : null;
        Allocate();
        ApplyLook();
    }

    private void Allocate()
    {
        int points = (profile.maxSamples - 1) * profile.pointsPerGap + 1;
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
        hidden = Mathf.Min(hidden, count);
    }

    private void Emit(bool keyed)
    {
        Vector3 tip = Unsnap(tipPoint.position);
        float speed = hasLastTip ? (tip - lastTip).magnitude / Time.deltaTime : 0f;
        lastTip = tip;
        hasLastTip = true;

        if (speed < profile.minTipSpeed) return;
        if (!InStrikeWindow()) return;

        Push(Unsnap(basePoint.position), tip);
        if (!keyed) hidden = Mathf.Min(hidden + 1, count);
    }

    // True when the blade on screen is where the clip has it this frame: a snap key, or no snap running.
    private bool ReadSnap()
    {
        snapMove = Vector3.zero;
        snapTurn = Quaternion.identity;
        if (pose == null || hand == null) return true;

        float evaluations = pose.SnapEvaluations;
        if (evaluations == lastEvaluations) return true;
        lastEvaluations = evaluations;

        float keys = pose.SnapKeyCount;
        bool keyed = keys != lastKeys;
        lastKeys = keys;
        pose.UnsnappedShift(handBone, out snapMove, out snapTurn);
        return keyed;
    }

    // Moves a point on the held blade to where the clip's live hand would carry it, in root space.
    private Vector3 Unsnap(Vector3 point)
    {
        if (hand == null) return space.InverseTransformPoint(point);

        Vector3 live = hand.position + snapMove + snapTurn * (point - hand.position);
        return space.InverseTransformPoint(live);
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

    private void Push(Vector3 basePosition, Vector3 tip)
    {
        int last = Mathf.Min(count, samples.Length - 1);
        for (int i = last; i > 0; i--) samples[i] = samples[i - 1];

        samples[0] = new Sample { basePosition = basePosition, tipPosition = tip, age = 0f };
        count = Mathf.Min(count + 1, samples.Length);
    }

    private void Draw()
    {
        int points = BuildStrip();
        if (points < 2) return;

        mesh.Clear();
        mesh.SetVertices(vertices, 0, points * 2);
        mesh.SetUVs(0, uvs, 0, points * 2);
        mesh.SetIndices(indices, 0, (points - 1) * 6, MeshTopology.Triangles, 0);
        Graphics.RenderMesh(renderParams, mesh, 0, space.localToWorldMatrix);
    }

    // Draws the samples from the last snap key back to the oldest.
    private int BuildStrip()
    {
        int first = hidden;
        int last = count - 1;
        if (last - first < 1) return 0;

        int written = 0;
        for (int i = first; i < last; i++) written = WriteGap(written, i, first, last);

        WritePoint(written, last - 1, 1f, first, last);
        return written + 1;
    }

    private int WriteGap(int written, int i, int first, int last)
    {
        int steps = profile.pointsPerGap;
        for (int s = 0; s < steps; s++) WritePoint(written + s, i, s / (float)steps, first, last);
        return written + steps;
    }

    // Catmull-Rom from sample i to i + 1, with the neighbours either side clamped to the drawn range.
    // uv.x is age (0 fresh, 1 gone), uv.y runs base (0) to tip (1); the shader cuts the shape from them.
    private void WritePoint(int point, int i, float t, int first, int last)
    {
        Sample before = samples[Mathf.Max(i - 1, first)];
        Sample from = samples[i];
        Sample to = samples[i + 1];
        Sample after = samples[Mathf.Min(i + 2, last)];

        float age = Mathf.Clamp01(Mathf.Lerp(from.age, to.age, t) / profile.lifetimeFrames);
        int v = point * 2;
        vertices[v] = CatmullRom(before.basePosition, from.basePosition, to.basePosition, after.basePosition, t);
        vertices[v + 1] = CatmullRom(before.tipPosition, from.tipPosition, to.tipPosition, after.tipPosition, t);
        uvs[v] = new Vector2(age, 0f);
        uvs[v + 1] = new Vector2(age, 1f);
    }

    private static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
    }
}
