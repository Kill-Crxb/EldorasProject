using System.Collections.Generic;
using UnityEngine;

// Quest definitions by id, from every Resources/QuestDatabase folder. Staging stand-in for a QuestManager under
// Manager_Brain (Quest_System.md §2): a lazy static keeps the Zoo working without the menu scene (Known Issues A1).
// Graduates into a manager shaped like ItemManager.

namespace CrabSystem
{
    public static class QuestLookup
    {
        private const string Folder = "QuestDatabase";

        private static Dictionary<string, QuestDefinition> byId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => byId = null;

        public static QuestDefinition Get(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return null;
            if (byId == null) Load();
            return byId.TryGetValue(questId, out QuestDefinition quest) ? quest : null;
        }

        private static void Load()
        {
            byId = new Dictionary<string, QuestDefinition>();
            foreach (QuestDefinition quest in Resources.LoadAll<QuestDefinition>(Folder))
            {
                if (string.IsNullOrEmpty(quest.questId))
                {
                    Debug.LogError($"[QuestLookup] {quest.name} has no questId.", quest);
                    continue;
                }
                if (byId.TryGetValue(quest.questId, out QuestDefinition other))
                {
                    Debug.LogError($"[QuestLookup] {quest.name} and {other.name} share the questId '{quest.questId}'.", quest);
                    continue;
                }
                byId.Add(quest.questId, quest);
            }
        }
    }
}
