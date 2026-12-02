using CrabSystem;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Stealth set-up (staging, Stealth_Build.md). Tools → Characters → Stealth → Set Up.
//
// Animator: adds a Crouch state to the Locomotion layer, a 1D blend of idle, walk and jog on MovementSpeed, entered on
// MovementState 4 (ParkourLocomotionHandler's crouch) from every other Locomotion state and left for the default state
// when it changes. Each clip's threshold is its own average speed. Running it again rebuilds the state.
// Prefab: puts StealthSystem and StealthFade on a Stealth child of the brain's own object, with the profile, or
// moves an existing one there (the first build parented it to the prefab root, where the brain never found it).
// A missing profile is created beside this tool's scripts.
// The clips default to the ForReadingAnims copies of the Katana Girl crouch set.

public class StealthSetupWindow : EditorWindow
{
    private const string CrouchState = "Crouch";
    private const string StateParam = "MovementState";
    private const string SpeedParam = "MovementSpeed";
    private const int CrouchStateValue = 4;
    private const float FadeSeconds = 0.15f;
    private const string ProfilePath = "Assets/_Staging/Stealth/StealthProfile_Default.asset";

    [SerializeField] private AnimatorController controller;
    [SerializeField] private AnimationClip idleClip;
    [SerializeField] private AnimationClip walkClip;
    [SerializeField] private AnimationClip jogClip;
    [SerializeField] private float fallbackWalkSpeed = 1f;
    [SerializeField] private float fallbackJogSpeed = 1.8f;
    [SerializeField] private GameObject brainPrefab;
    [SerializeField] private StealthProfile profile;

    [MenuItem("Tools/Characters/Stealth/Set Up")]
    private static void Open()
    {
        var window = GetWindow<StealthSetupWindow>("Stealth Set Up");
        window.FillDefaults();
    }

    private void FillDefaults()
    {
        if (controller == null) controller = Find<AnimatorController>("HumanoidAnimator_v2 t:AnimatorController");
        if (brainPrefab == null) brainPrefab = Find<GameObject>("Base_PC t:Prefab");
        if (profile == null) profile = AssetDatabase.LoadAssetAtPath<StealthProfile>(ProfilePath);
        if (controller == null) return;

        if (idleClip == null) idleClip = StateClip("KG K_Crouch_Idle");
        if (walkClip == null) walkClip = StateClip("KG K_Crouch_Walk");
        if (jogClip == null) jogClip = StateClip("KG K_Crouch_Jog");
    }

    private void OnGUI()
    {
        controller = (AnimatorController)EditorGUILayout.ObjectField("Animator", controller, typeof(AnimatorController), false);
        idleClip = (AnimationClip)EditorGUILayout.ObjectField("Crouch idle", idleClip, typeof(AnimationClip), false);
        walkClip = (AnimationClip)EditorGUILayout.ObjectField("Crouch walk", walkClip, typeof(AnimationClip), false);
        jogClip = (AnimationClip)EditorGUILayout.ObjectField("Crouch jog", jogClip, typeof(AnimationClip), false);
        fallbackWalkSpeed = EditorGUILayout.FloatField("Walk speed if in place", fallbackWalkSpeed);
        fallbackJogSpeed = EditorGUILayout.FloatField("Jog speed if in place", fallbackJogSpeed);
        EditorGUILayout.Space();
        brainPrefab = (GameObject)EditorGUILayout.ObjectField("Brain prefab", brainPrefab, typeof(GameObject), false);
        profile = (StealthProfile)EditorGUILayout.ObjectField("Profile (blank = create)", profile, typeof(StealthProfile), false);
        EditorGUILayout.Space();

        if (GUILayout.Button("Fill defaults")) FillDefaults();
        if (GUILayout.Button("Set Up")) SetUp();
    }

    private void SetUp()
    {
        if (controller == null || idleClip == null || walkClip == null || jogClip == null)
        {
            Debug.LogError("[StealthSetup] Pick the Animator and all three crouch clips first.");
            return;
        }

        BuildCrouchState();
        if (brainPrefab != null) AddModules();
        AssetDatabase.SaveAssets();
    }

    private void BuildCrouchState()
    {
        int layer = LayerIndex(AnimationLayerNames.Locomotion);
        if (layer < 0)
        {
            Debug.LogError($"[StealthSetup] {controller.name} has no {AnimationLayerNames.Locomotion} layer.", controller);
            return;
        }

        AnimatorStateMachine machine = controller.layers[layer].stateMachine;
        RemoveOld(machine);

        AnimatorState crouch = controller.CreateBlendTreeInController(CrouchState, out BlendTree tree, layer);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = SpeedParam;
        tree.useAutomaticThresholds = false;

        float walk = ClipSpeed(walkClip, fallbackWalkSpeed);
        float jog = Mathf.Max(ClipSpeed(jogClip, fallbackJogSpeed), walk + 0.1f);
        tree.AddChild(idleClip, 0f);
        tree.AddChild(walkClip, walk);
        tree.AddChild(jogClip, jog);

        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state == crouch) continue;
            AddTransition(child.state, crouch, AnimatorConditionMode.Equals);
        }

        AnimatorState back = machine.defaultState != crouch ? machine.defaultState : null;
        if (back != null) AddTransition(crouch, back, AnimatorConditionMode.NotEqual);

        EditorUtility.SetDirty(controller);
        Debug.Log($"[StealthSetup] Crouch state built on {controller.name}: walk {walk:0.00} m/s, jog {jog:0.00} m/s.", controller);
    }

    private void RemoveOld(AnimatorStateMachine machine)
    {
        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state.name != CrouchState) continue;

            if (child.state.motion is BlendTree oldTree) AssetDatabase.RemoveObjectFromAsset(oldTree);
            machine.RemoveState(child.state);
            return;
        }
    }

    private static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = FadeSeconds;
        transition.AddCondition(mode, CrouchStateValue, StateParam);
    }

    private void AddModules()
    {
        if (profile == null) profile = CreateProfile();

        string path = AssetDatabase.GetAssetPath(brainPrefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);

        // Modules sign up by sitting under the brain's own object (Component_Brain), not the prefab root.
        ControllerBrain brain = root.GetComponentInChildren<ControllerBrain>(true);
        if (brain == null)
        {
            Debug.LogError($"[StealthSetup] {brainPrefab.name} has no ControllerBrain.", brainPrefab);
            PrefabUtility.UnloadPrefabContents(root);
            return;
        }

        StealthSystem existing = root.GetComponentInChildren<StealthSystem>(true);
        if (existing == null) AddHolder(brain.transform);
        if (existing != null && !existing.transform.IsChildOf(brain.transform)) MoveHolder(existing.transform, brain.transform);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private void AddHolder(Transform brain)
    {
        var holder = new GameObject("Stealth");
        holder.transform.SetParent(brain, false);
        var system = holder.AddComponent<StealthSystem>();
        holder.AddComponent<StealthFade>();

        var serialized = new SerializedObject(system);
        serialized.FindProperty("profile").objectReferenceValue = profile;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Debug.Log($"[StealthSetup] Added StealthSystem and StealthFade to {brainPrefab.name}.", brainPrefab);
    }

    private void MoveHolder(Transform holder, Transform brain)
    {
        holder.SetParent(brain, false);
        Debug.Log($"[StealthSetup] Moved {holder.name} under {brain.name} on {brainPrefab.name}.", brainPrefab);
    }

    private static StealthProfile CreateProfile()
    {
        var asset = CreateInstance<StealthProfile>();
        AssetDatabase.CreateAsset(asset, ProfilePath);
        return asset;
    }

    private int LayerIndex(string layerName)
    {
        AnimatorControllerLayer[] layers = controller.layers;
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i].name == layerName) return i;
        }
        return -1;
    }

    private AnimationClip StateClip(string stateName)
    {
        foreach (AnimatorControllerLayer layer in controller.layers)
        {
            foreach (ChildAnimatorState child in layer.stateMachine.states)
            {
                if (child.state.name == stateName) return child.state.motion as AnimationClip;
            }
        }
        return null;
    }

    private static float ClipSpeed(AnimationClip clip, float fallback)
    {
        float speed = clip.averageSpeed.magnitude;
        return speed > 0.05f ? speed : fallback;
    }

    private static T Find<T>(string filter) where T : Object
    {
        string[] guids = AssetDatabase.FindAssets(filter);
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }
}
