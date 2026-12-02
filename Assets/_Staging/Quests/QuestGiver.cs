using System.Collections.Generic;
using UnityEngine;

// An NPC's quests, offered through its conversation (IDialogueOptionSource). Opening a conversation counts as a
// Talk with this NPC's archetype id, so "come back to me" is an ordinary Talk objective and turning in needs no
// option. Offer → Accept / Not now is held for the current conversation only.

namespace CrabSystem
{
    public class QuestGiver : MonoBehaviour, IBrainModule, IDialogueOptionSource
    {
        [SerializeField] private List<QuestDefinition> quests = new List<QuestDefinition>();

        private ControllerBrain brain;
        private DialogueSystem dialogue;
        private QuestDefinition offered;

        public bool IsEnabled { get; set; } = true;
        public IReadOnlyList<QuestDefinition> Quests => quests;

        public void Initialize(ControllerBrain controllerBrain)
        {
            brain = controllerBrain;
            dialogue = brain.GetModule<DialogueSystem>();
            if (dialogue == null) Debug.LogError($"[QuestGiver] {brain.name} has no DialogueSystem to offer quests through.", this);
        }

        public void UpdateModule() { }

        public void ConversationStarted(ControllerBrain actor)
        {
            offered = null;
            QuestSystem log = actor.GetModule<QuestSystem>();
            if (log == null || brain.Identity == null) return;

            List<QuestDefinition> wasActive = ActiveHere(log);
            log.Report(ObjectiveType.Talk, brain.Identity.ArchetypeId);

            foreach (QuestDefinition quest in wasActive)
                if (log.IsCompleted(quest.questId)) dialogue.Say(quest.completeText);
        }

        public void CollectOptions(ControllerBrain actor, List<DialogueChoice> into)
        {
            QuestSystem log = actor.GetModule<QuestSystem>();
            if (log == null) return;

            if (offered != null)
            {
                QuestDefinition quest = offered;
                into.Add(new DialogueChoice("Accept", () => AcceptOffer(log, quest)));
                into.Add(new DialogueChoice("Not now", DeclineOffer));
                return;
            }

            foreach (QuestDefinition quest in quests)
            {
                if (!log.CanAccept(quest)) continue;
                QuestDefinition picked = quest;
                into.Add(new DialogueChoice($"[Quest] {quest.displayName}", () => Offer(picked)));
            }
        }

        private List<QuestDefinition> ActiveHere(QuestSystem log)
        {
            var found = new List<QuestDefinition>();
            foreach (QuestDefinition quest in quests)
                if (quest != null && log.IsActive(quest.questId)) found.Add(quest);
            return found;
        }

        private void Offer(QuestDefinition quest)
        {
            offered = quest;
            dialogue.Say(quest.offerText);
        }

        private void AcceptOffer(QuestSystem log, QuestDefinition quest)
        {
            offered = null;
            if (log.Accept(quest)) dialogue.Say(quest.acceptText);
        }

        private void DeclineOffer()
        {
            offered = null;
            dialogue.Say(dialogue.Database != null ? dialogue.Database.greetingText : "");
        }
    }
}
