using System;
using System.Collections.Generic;
using CrabSystem.Progression;
using UnityEngine;

// The player's quests (Quest_System.md §2): what's active, objective counters, what's done. Saved as quests.json.
// Progress counts the moment it happens and stages pay the moment they complete (Q1, no banking).
//
// Objectives hear about the world through Report, an entry point the server can own: kills come from this brain's
// own DamageSystem.OnKill (matched on the victim's archetype id), Talk from a QuestGiver when a conversation opens,
// Reach from a QuestLocation trigger, Find from the inventory's OnItemAdded (never raised by a load, B18), Interact
// from this brain's InteractionSystem. Have is a state objective: recounted whenever the inventory changes, so it
// can go back down until its stage completes. Nothing else needs to know quests exist.

namespace CrabSystem
{
    [Serializable]
    public class QuestProgress
    {
        public string questId;
        public int stage;
        public int[] counts;
    }

    [Serializable]
    public class QuestSaveData
    {
        public int version = 1;
        public List<QuestProgress> active = new List<QuestProgress>();
        public List<string> completed = new List<string>();
    }

    public class QuestSystem : MonoBehaviour, IBrainModule, ISaveable
    {
        [Header("Text")]
        [SerializeField] private Color questColor = new Color(1f, 0.82f, 0.35f);
        [SerializeField] private Color xpColor = new Color(0.55f, 0.85f, 1f);
        [SerializeField] private float textScale = 0.6f;
        [SerializeField] private float textHeight = 2.1f;

        private ControllerBrain brain;
        private DamageSystem damage;
        private InventorySystem inventory;
        private InteractionSystem interaction;
        private readonly List<QuestProgress> active = new List<QuestProgress>();
        private readonly HashSet<string> completed = new HashSet<string>();

        public bool IsEnabled { get; set; } = true;
        public bool PlayerOnly => true;
        public int LoadOrder => 1100;
        public IReadOnlyList<QuestProgress> Active => active;

        public event Action Changed;
        public event Action<ISaveable> Dirty;

        public void Initialize(ControllerBrain controllerBrain)
        {
            brain = controllerBrain;
            damage = brain.Damage;
            inventory = brain.GetModule<InventorySystem>();
            interaction = brain.GetModule<InteractionSystem>();

            if (damage != null) damage.OnKill += HandleKill;
            if (inventory != null) inventory.OnItemAdded += HandleItemAdded;
            if (inventory != null) inventory.OnInventoryChanged += RecountHave;
            if (interaction != null) interaction.InteractedWith += HandleInteracted;
            if (interaction != null) interaction.Used += HandleUsed;
        }

        void OnDestroy()
        {
            if (damage != null) damage.OnKill -= HandleKill;
            if (inventory != null) inventory.OnItemAdded -= HandleItemAdded;
            if (inventory != null) inventory.OnInventoryChanged -= RecountHave;
            if (interaction != null) interaction.InteractedWith -= HandleInteracted;
            if (interaction != null) interaction.Used -= HandleUsed;
        }

        public void UpdateModule() { }

        public bool IsCompleted(string questId) => completed.Contains(questId);

        public bool IsActive(string questId) => Find(questId) != null;

        public bool CanAccept(QuestDefinition quest)
        {
            if (quest == null || quest.stages.Count == 0) return false;
            if (IsActive(quest.questId) || IsCompleted(quest.questId)) return false;
            return string.IsNullOrEmpty(quest.requiresQuestId) || IsCompleted(quest.requiresQuestId);
        }

        public bool Accept(QuestDefinition quest)
        {
            if (!CanAccept(quest)) return false;

            var progress = new QuestProgress { questId = quest.questId, stage = 0, counts = new int[quest.stages[0].objectives.Count] };
            active.Add(progress);
            Announce($"Quest accepted: {quest.displayName}", questColor);
            RecountHave(quest, progress);
            Notify();
            return true;
        }

        public void Report(ObjectiveType type, string targetId, int amount = 1)
        {
            if (string.IsNullOrEmpty(targetId) || amount <= 0) return;

            bool changed = false;
            // A snapshot: paying a stage can grant items, whose events re-enter here and finish other quests.
            foreach (QuestProgress progress in active.ToArray())
                changed |= active.Contains(progress) && Advance(progress, type, targetId, amount);

            if (changed) Notify();
        }

        // True while an active stage still needs the player to reach this location.
        public bool WantsLocation(string locationId)
        {
            foreach (QuestProgress progress in active)
            {
                QuestStage stage = CurrentStage(progress);
                if (stage == null) continue;
                for (int o = 0; o < stage.objectives.Count; o++)
                {
                    QuestObjective objective = stage.objectives[o];
                    if (objective.type != ObjectiveType.Reach || objective.targetId != locationId) continue;
                    if (progress.counts[o] < objective.requiredCount) return true;
                }
            }
            return false;
        }

        public QuestStage CurrentStage(QuestProgress progress)
        {
            QuestDefinition quest = QuestLookup.Get(progress.questId);
            if (quest == null || progress.stage >= quest.stages.Count) return null;
            return quest.stages[progress.stage];
        }

        private QuestProgress Find(string questId)
        {
            foreach (QuestProgress progress in active)
                if (progress.questId == questId) return progress;
            return null;
        }

        private void HandleKill(ControllerBrain victim)
        {
            if (victim == null || victim.Identity == null) return;
            Report(ObjectiveType.Kill, victim.Identity.ArchetypeId);
        }

        private void HandleItemAdded(ItemInstance item) => Report(ObjectiveType.Find, item.definitionId, item.stackCount);

        private void HandleInteracted(InteractionSystem target) => Report(ObjectiveType.Interact, QuestTarget.IdOf(target.gameObject, target.Brain));

        private void HandleUsed(IUsable usable)
        {
            var component = usable as Component;
            if (component != null) Report(ObjectiveType.Interact, QuestTarget.IdOf(component.gameObject, null));
        }

        private void RecountHave()
        {
            bool changed = false;
            foreach (QuestProgress progress in active.ToArray())
                changed |= active.Contains(progress) && RecountHave(QuestLookup.Get(progress.questId), progress);

            if (changed) Notify();
        }

        // Sets each Have counter to what the inventory holds now (capped at the need), then completes the stage if
        // that finished it. Returns whether any counter moved.
        private bool RecountHave(QuestDefinition quest, QuestProgress progress)
        {
            IInventoryProvider items = inventory;
            if (quest == null || items == null || progress.stage >= quest.stages.Count) return false;

            QuestStage stage = quest.stages[progress.stage];
            bool changed = false;
            for (int o = 0; o < stage.objectives.Count; o++)
            {
                QuestObjective objective = stage.objectives[o];
                if (objective.type != ObjectiveType.Have) continue;

                int held = Mathf.Min(objective.requiredCount, items.GetItemCount(objective.targetId));
                if (held == progress.counts[o]) continue;

                progress.counts[o] = held;
                changed = true;
            }

            if (changed && StageDone(stage, progress)) CompleteStage(quest, progress);
            return changed;
        }

        private bool Advance(QuestProgress progress, ObjectiveType type, string targetId, int amount)
        {
            QuestDefinition quest = QuestLookup.Get(progress.questId);
            if (quest == null || progress.stage >= quest.stages.Count) return false;

            QuestStage stage = quest.stages[progress.stage];
            bool counted = false;
            for (int o = 0; o < stage.objectives.Count; o++)
            {
                QuestObjective objective = stage.objectives[o];
                if (objective.type != type || objective.targetId != targetId) continue;
                if (progress.counts[o] >= objective.requiredCount) continue;

                progress.counts[o] = Mathf.Min(objective.requiredCount, progress.counts[o] + amount);
                counted = true;
                if (objective.requiredCount > 1) Announce($"{objective.label} {progress.counts[o]}/{objective.requiredCount}", questColor);
            }

            if (!counted) return false;
            if (StageDone(stage, progress)) CompleteStage(quest, progress);
            return true;
        }

        private static bool StageDone(QuestStage stage, QuestProgress progress)
        {
            for (int o = 0; o < stage.objectives.Count; o++)
                if (progress.counts[o] < stage.objectives[o].requiredCount) return false;
            return true;
        }

        private void CompleteStage(QuestDefinition quest, QuestProgress progress)
        {
            Pay(quest, progress.stage);
            progress.stage++;

            if (progress.stage < quest.stages.Count)
            {
                progress.counts = new int[quest.stages[progress.stage].objectives.Count];
                RecountHave(quest, progress);
                return;
            }

            active.Remove(progress);
            completed.Add(quest.questId);
            Announce($"Quest complete: {quest.displayName}", questColor);
        }

        private void Pay(QuestDefinition quest, int stageIndex)
        {
            QuestStage stage = quest.stages[stageIndex];

            if (stage.xp > 0 && brain.RPG != null)
            {
                brain.RPG.AddXP(stage.xp);
                Announce($"+{stage.xp} XP", xpColor);
            }

            GiveItems(stage);
            ApplyRewards(quest, stageIndex);
        }

        private void GiveItems(QuestStage stage)
        {
            if (stage.items.Count == 0) return;

            IInventoryProvider inventory = brain.GetProvider<IInventoryProvider>();
            if (inventory == null)
            {
                Debug.LogError($"[QuestSystem] {brain.name} has no inventory for quest items.", this);
                return;
            }

            foreach (QuestItemGrant grant in stage.items)
                if (!inventory.AddItem(grant.itemId, grant.quantity))
                    Debug.LogWarning($"[QuestSystem] {brain.name}: no room for {grant.quantity} {grant.itemId}.", this);
        }

        // Keyed per stage, so re-applying on load replaces rather than stacks. Quest rewards are permanent: never removed.
        private void ApplyRewards(QuestDefinition quest, int stageIndex)
        {
            string key = $"quest:{quest.questId}:{stageIndex}";
            foreach (Reward reward in quest.stages[stageIndex].rewards)
                if (reward != null) reward.Apply(new RewardContext(brain, key));
        }

        private void Announce(string text, Color color)
        {
            DamageNumberManager.Say(text, brain.transform.position + Vector3.up * textHeight, color, textScale);
        }

        private void Notify()
        {
            Changed?.Invoke();
            Dirty?.Invoke(this);
            QuestLocation.RefreshAll(this);
        }

        public string GetSaveId() => "quests";

        public int GetSaveVersion() => 1;

        public string GetSaveData()
        {
            var data = new QuestSaveData { active = active, completed = new List<string>(completed) };
            return JsonUtility.ToJson(data);
        }

        public void LoadSaveData(string json)
        {
            active.Clear();
            completed.Clear();

            QuestSaveData data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<QuestSaveData>(json);
            if (data != null)
            {
                foreach (string questId in data.completed) RestoreCompleted(questId);
                foreach (QuestProgress progress in data.active) RestoreActive(progress);
            }

            RecountHave();
            Changed?.Invoke();
            QuestLocation.RefreshAll(this);
        }

        private void RestoreCompleted(string questId)
        {
            if (!completed.Add(questId)) return;

            QuestDefinition quest = QuestLookup.Get(questId);
            if (quest == null) return;
            for (int s = 0; s < quest.stages.Count; s++) ApplyRewards(quest, s);
        }

        // A quest edited since the save keeps what still fits: a stage past the end is dropped, counters are resized.
        private void RestoreActive(QuestProgress progress)
        {
            QuestDefinition quest = QuestLookup.Get(progress.questId);
            if (quest == null || progress.stage >= quest.stages.Count)
            {
                Debug.LogWarning($"[QuestSystem] Dropped saved quest '{progress.questId}': no such quest or stage.", this);
                return;
            }

            int needed = quest.stages[progress.stage].objectives.Count;
            if (progress.counts == null || progress.counts.Length != needed) Array.Resize(ref progress.counts, needed);

            for (int s = 0; s < progress.stage; s++) ApplyRewards(quest, s);
            active.Add(progress);
        }
    }
}
