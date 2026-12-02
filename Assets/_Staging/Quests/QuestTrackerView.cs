using System.Text;
using TMPro;
using UnityEngine;

// HUD list of the player's active quests and their objectives. Rebuilt only when the quest log changes.

namespace CrabSystem
{
    public class QuestTrackerView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI text;
        [SerializeField] private Color titleColor = new Color(1f, 0.82f, 0.35f);
        [SerializeField] private Color doneColor = new Color(0.6f, 0.6f, 0.6f);

        private readonly StringBuilder builder = new StringBuilder();
        private QuestSystem quests;

        void OnEnable()
        {
            GameEvents.OnLoadCompleted += Bind;
            Bind();
        }

        void OnDisable()
        {
            GameEvents.OnLoadCompleted -= Bind;
            Unbind();
        }

        private void Bind()
        {
            Unbind();
            quests = PlayerBrainAccess.Find()?.GetModule<QuestSystem>();
            if (quests != null) quests.Changed += Rebuild;
            Rebuild();
        }

        private void Unbind()
        {
            if (quests != null) quests.Changed -= Rebuild;
            quests = null;
        }

        private void Rebuild()
        {
            if (text == null) return;

            builder.Clear();
            if (quests != null)
                foreach (QuestProgress progress in quests.Active) AppendQuest(progress);

            text.text = builder.ToString();
        }

        private void AppendQuest(QuestProgress progress)
        {
            QuestDefinition quest = QuestLookup.Get(progress.questId);
            QuestStage stage = quests.CurrentStage(progress);
            if (quest == null || stage == null) return;

            builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(titleColor)).Append('>')
                   .Append(quest.displayName).Append("</color>\n");

            for (int o = 0; o < stage.objectives.Count; o++)
            {
                QuestObjective objective = stage.objectives[o];
                bool done = progress.counts[o] >= objective.requiredCount;
                if (done) builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(doneColor)).Append('>');
                builder.Append("  - ").Append(objective.label);
                if (objective.requiredCount > 1) builder.Append(' ').Append(progress.counts[o]).Append('/').Append(objective.requiredCount);
                if (done) builder.Append("</color>");
                builder.Append('\n');
            }
            builder.Append('\n');
        }
    }
}
