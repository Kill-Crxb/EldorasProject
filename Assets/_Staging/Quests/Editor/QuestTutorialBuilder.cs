using System.Collections.Generic;
using System.IO;
using CrabSystem;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Crab > Quests > Build Zoo Tutorial. Writes the three tutorial quests, makes Sloana a talkable quest giver,
// adds QuestSystem to Base_PC, and puts Sloana, the training-ground marker and the quest tracker into the open Zoo.
// Safe to re-run: quests are updated in place, scene objects are found by name and moved, not duplicated.
// Enemies for Pest Control are placed by hand (Dashboard > Play > Enemies).

public static class QuestTutorialBuilder
{
    private const string QuestFolder = "Assets/Database/Resources/QuestDatabase/Tutorial";
    private const string SloanaPrefab = "Assets/Database/Characters/NPCs/Sloana/NPC_Sloana.prefab";
    private const string SloanaDialogue = "Assets/Database/Characters/NPCs/Sloana/Dialogue_Sloana.asset";
    private const string PlayerPrefab = "Assets/Database/Characters/PlayerCharacter/Base_PC.prefab";
    private const string GlowPrefab = "Assets/Database/VFX/Loot/VFX_LootGlow_Placeholder.prefab";
    private const string ZooScene = "Assets/Database/Scenes/Zoo.unity";
    private const string InteractableLayer = "Interactable";

    private const string GiverId = "npc_sloana";
    private const string LocationId = "zoo_training_ground";
    private const string SpawnName = "PlayerSpawnPoint";
    private const string GiverName = "Quest_Sloana";
    private const string LocationName = "QuestLocation_TrainingGround";
    private const string TrackerName = "QuestTracker";

    private static readonly Vector3 GiverOffset = new Vector3(0f, 0f, 4f);
    private static readonly Vector3 LocationOffset = new Vector3(10f, 0f, 16f);
    private const float LocationRadius = 3f;

    [MenuItem("Tools/Crab/Quests/Build Zoo Tutorial")]
    public static void Build()
    {
        if (EditorSceneManager.GetActiveScene().path != ZooScene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ZooScene);
        }

        Transform spawn = GameObject.Find(SpawnName)?.transform;
        if (spawn == null)
        {
            Debug.LogError($"[QuestTutorialBuilder] No {SpawnName} in the Zoo.");
            return;
        }

        QuestDefinition firstSteps = FirstSteps();
        QuestDefinition pestControl = PestControl();
        QuestDefinition pelts = Pelts();
        AssetDatabase.SaveAssets();

        SetUpSloana(new List<QuestDefinition> { firstSteps, pestControl, pelts }, Dialogue());
        AddQuestSystem();
        PlaceGiver(spawn);
        PlaceLocation(spawn);
        PlaceTracker();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("[QuestTutorialBuilder] Done. Place 3 Rabbits and 2 Slimes with Dashboard > Play > Enemies, then talk to Sloana.");
    }

    private static QuestDefinition FirstSteps()
    {
        QuestDefinition quest = Quest("Quest_FirstSteps", "tutorial_first_steps", "First Steps", "");
        quest.description = "Sloana wants to see you can find your way to the training ground.";
        quest.offerText = "New around here? Before I trust you with anything, walk out to the training ground. Look for the glow, then come back.";
        quest.acceptText = "Off you go. It's not far.";
        quest.completeText = "You found it, and you came back. That's more than most manage.";
        quest.stages = new List<QuestStage>
        {
            Stage("Find the training ground", 0, Objective(ObjectiveType.Reach, LocationId, 1, "Find the training ground")),
            Stage("Return to Sloana", 50, Objective(ObjectiveType.Talk, GiverId, 1, "Return to Sloana"))
        };
        return Save(quest);
    }

    private static QuestDefinition PestControl()
    {
        QuestDefinition quest = Quest("Quest_PestControl", "tutorial_pest_control", "Pest Control", "tutorial_first_steps");
        quest.description = "Rabbits and slimes are overrunning the Zoo. Thin them out.";
        quest.offerText = "Now for some real work. The rabbits and slimes are everywhere. Kill three rabbits and two slimes, then report back.";
        quest.acceptText = "Mind the slimes. They hit harder than they look.";
        quest.completeText = "Much quieter already. Here, you've earned this.";
        quest.stages = new List<QuestStage>
        {
            Stage("Clear the pests", 0,
                Objective(ObjectiveType.Kill, "rabbit", 3, "Rabbits slain"),
                Objective(ObjectiveType.Kill, "slime", 2, "Slimes slain")),
            Stage("Return to Sloana", 120, Objective(ObjectiveType.Talk, GiverId, 1, "Return to Sloana"))
        };
        return Save(quest);
    }

    // Interact (loot a rabbit corpse) and Have (pelts in the bag; drop one and the count goes back down).
    private static QuestDefinition Pelts()
    {
        QuestDefinition quest = Quest("Quest_Pelts", "tutorial_pelts", "Pelts for Sloana", "tutorial_pest_control");
        quest.description = "Sloana wants rabbit pelts. Search the rabbits you kill.";
        quest.offerText = "Those rabbits are good for more than target practice. Search a few and bring me two pelts.";
        quest.acceptText = "Two pelts. Don't sell them before I see them.";
        quest.completeText = "Good, clean pelts. Keep them, I just wanted to see you check your kills.";
        quest.stages = new List<QuestStage>
        {
            Stage("Gather pelts", 0,
                Objective(ObjectiveType.Interact, "rabbit", 1, "Search a rabbit"),
                Objective(ObjectiveType.Have, "rabbit_pelt", 2, "Rabbit pelts")),
            Stage("Return to Sloana", 80, Objective(ObjectiveType.Talk, GiverId, 1, "Return to Sloana"))
        };
        return Save(quest);
    }

    private static QuestDefinition Quest(string assetName, string questId, string displayName, string requires)
    {
        Folder(QuestFolder);
        string path = $"{QuestFolder}/{assetName}.asset";
        var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
        if (quest == null)
        {
            quest = ScriptableObject.CreateInstance<QuestDefinition>();
            AssetDatabase.CreateAsset(quest, path);
        }
        quest.questId = questId;
        quest.displayName = displayName;
        quest.requiresQuestId = requires;
        return quest;
    }

    private static QuestStage Stage(string name, int xp, params QuestObjective[] objectives)
    {
        return new QuestStage { stageName = name, xp = xp, objectives = new List<QuestObjective>(objectives) };
    }

    private static QuestObjective Objective(ObjectiveType type, string targetId, int count, string label)
    {
        return new QuestObjective { type = type, targetId = targetId, requiredCount = count, label = label };
    }

    private static QuestDefinition Save(QuestDefinition quest)
    {
        EditorUtility.SetDirty(quest);
        return quest;
    }

    private static DialogueDatabase Dialogue()
    {
        var dialogue = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(SloanaDialogue);
        if (dialogue != null) return dialogue;

        dialogue = ScriptableObject.CreateInstance<DialogueDatabase>();
        dialogue.greetingText = "Well met. Looking for something to do?";
        dialogue.options = new DialogueOptionData[0];
        AssetDatabase.CreateAsset(dialogue, SloanaDialogue);
        return dialogue;
    }

    // Base_NPC inherits Base_PC's interaction setup: not interactable, on the Player layer (the player only detects
    // Interactable) and single-use. Corpses get the same fix from the loot tool, plus SetInteractable at runtime.
    private static void SetUpSloana(List<QuestDefinition> quests, DialogueDatabase dialogue)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(SloanaPrefab);
        ControllerBrain brain = root.GetComponentInChildren<ControllerBrain>(true);

        QuestGiver giver = root.GetComponentInChildren<QuestGiver>(true);
        if (giver == null) giver = Child<QuestGiver>(brain.transform, "Quest_Giver");
        SetQuests(giver, "quests", quests);

        DialogueSystem talk = root.GetComponentInChildren<DialogueSystem>(true);
        if (talk != null) SetObject(talk, "database", dialogue);

        InteractionSystem interaction = root.GetComponentInChildren<InteractionSystem>(true);
        if (interaction != null)
        {
            interaction.gameObject.layer = LayerMask.NameToLayer(InteractableLayer);
            var serialized = new SerializedObject(interaction);
            serialized.FindProperty("isInteractable").boolValue = true;
            serialized.FindProperty("interactionAction").enumValueIndex = (int)InteractionAction.Talk;
            serialized.FindProperty("canInteractMultipleTimes").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        PrefabUtility.SaveAsPrefabAsset(root, SloanaPrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void AddQuestSystem()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        if (root.GetComponentInChildren<QuestSystem>(true) == null)
        {
            ControllerBrain brain = root.GetComponentInChildren<ControllerBrain>(true);
            Child<QuestSystem>(brain.transform, "Quest_System");
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void PlaceGiver(Transform spawn)
    {
        GameObject giver = GameObject.Find(GiverName);
        if (giver == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SloanaPrefab);
            giver = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            giver.name = GiverName;
        }
        giver.transform.position = Ground(spawn.TransformPoint(GiverOffset));
        giver.transform.rotation = Quaternion.LookRotation(Flat(spawn.position - giver.transform.position));
    }

    private static void PlaceLocation(Transform spawn)
    {
        GameObject location = GameObject.Find(LocationName);
        if (location == null)
        {
            location = new GameObject(LocationName);
            var sphere = location.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = LocationRadius;
            location.AddComponent<QuestLocation>();

            var glow = AssetDatabase.LoadAssetAtPath<GameObject>(GlowPrefab);
            GameObject marker = glow != null ? (GameObject)PrefabUtility.InstantiatePrefab(glow, location.transform) : null;
            QuestLocation component = location.GetComponent<QuestLocation>();
            SetString(component, "locationId", LocationId);
            if (marker != null) SetObject(component, "marker", marker);
        }
        location.transform.position = Ground(spawn.TransformPoint(LocationOffset)) + Vector3.up;
    }

    private static void PlaceTracker()
    {
        if (GameObject.Find(TrackerName) != null) return;

        var canvasObject = new GameObject(TrackerName, typeof(Canvas), typeof(CanvasScaler));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var textObject = new GameObject("Text", typeof(RectTransform));
        textObject.transform.SetParent(canvasObject.transform, false);
        var rect = (RectTransform)textObject.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-40f, -220f);
        rect.sizeDelta = new Vector2(420f, 400f);

        var text = textObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = 22;
        text.alignment = TextAlignmentOptions.TopRight;
        text.raycastTarget = false;

        var view = canvasObject.AddComponent<QuestTrackerView>();
        SetObject(view, "text", text);
    }

    private static T Child<T>(Transform parent, string name) where T : Component
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child.AddComponent<T>();
    }

    private static Vector3 Ground(Vector3 point)
    {
        var ray = new Ray(point + Vector3.up * 50f, Vector3.down);
        return Physics.Raycast(ray, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude > 0.001f ? direction : Vector3.forward;
    }

    private static void SetQuests(Object target, string field, List<QuestDefinition> quests)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty list = serialized.FindProperty(field);
        list.arraySize = quests.Count;
        for (int i = 0; i < quests.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = quests[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObject(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetString(Object target, string field, string value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).stringValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
