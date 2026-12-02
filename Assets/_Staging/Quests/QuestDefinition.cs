using System;
using System.Collections.Generic;
using CrabSystem.Progression;
using UnityEngine;

// A quest as authored (Quest_System.md §2.1): stages of objectives, each stage paying on completion. Never written at
// runtime; a character's progress lives in its QuestSystem save. questId and the order of a shipped stage's
// objectives are write-once, since saves key on them (counters are positional).

namespace CrabSystem
{
    public enum ObjectiveType
    {
        Kill,
        Reach,
        Talk,
        Find,
        Interact,
        Have
    }

    [CreateAssetMenu(fileName = "Quest_New", menuName = "CrabSystem/Quests/Quest")]
    public class QuestDefinition : ScriptableObject
    {
        public string questId;
        public string displayName;
        [TextArea(2, 4)] public string description;

        [Tooltip("Completed before this one is offered. Empty for none.")]
        public string requiresQuestId;

        [Header("Giver lines")]
        [TextArea(2, 4)] public string offerText;
        [TextArea(2, 4)] public string acceptText;
        [TextArea(2, 4)] public string completeText;

        public List<QuestStage> stages = new List<QuestStage>();
    }

    [Serializable]
    public class QuestStage
    {
        public string stageName;
        public List<QuestObjective> objectives = new List<QuestObjective>();

        [Header("Paid when the stage completes")]
        [Min(0)] public int xp;
        public List<QuestItemGrant> items = new List<QuestItemGrant>();
        [Tooltip("Applied under the key quest:{questId}:{stage}, and again on load, so it never stacks.")]
        public List<Reward> rewards = new List<Reward>();
    }

    [Serializable]
    public class QuestObjective
    {
        public ObjectiveType type;
        [Tooltip("Kill / Talk: an archetype id. Reach: a QuestLocation's locationId. Find / Have: an item id. " +
                 "Interact: a QuestTarget's targetId, or an archetype id for an NPC or corpse without one.")]
        public string targetId;
        [Min(1)] public int requiredCount = 1;
        [Tooltip("Shown in the tracker, e.g. \"Rabbits slain\".")]
        public string label;
    }

    [Serializable]
    public class QuestItemGrant
    {
        [IdRef(IdKind.Item)] public string itemId;
        [Min(1)] public int quantity = 1;
    }
}
