using CrabSystem.Progression;
using UnityEngine;

// A cross stat, "X per Y": +perPoint of each target stat per point of the source stat, for as long as the reward is
// held ("+0.5 Finesse per Spirit"). StatScalingModule keeps it in step with the source.

namespace CrabSystem
{
    [CreateAssetMenu(fileName = "Reward_StatScaling", menuName = "CrabSystem/Rewards/Stat Scaling")]
    public class StatScalingReward : Reward
    {
        [Tooltip("The stat that drives it, e.g. 'core.spirit'.")]
        [IdRef(IdKind.Stat)] [SerializeField] private string sourceStatId;

        [Tooltip("Stat ids this adds to, e.g. 'core.finesse'.")]
        [IdRef(IdKind.Stat)] [SerializeField] private string[] targetStatIds;

        [Tooltip("Added to each target per point of the source. Negative for a downside.")]
        [SerializeField] private float perPoint = 0.5f;

        public string SourceStatId => sourceStatId;
        public string[] TargetStatIds => targetStatIds;

        public override void Apply(RewardContext context)
        {
            StatScalingModule scaling = context.Brain != null ? context.Brain.GetModule<StatScalingModule>() : null;
            if (scaling == null)
            {
                Debug.LogError($"[{name}] No StatScalingModule on {(context.Brain != null ? context.Brain.name : "null brain")}", this);
                return;
            }

            scaling.Add(context.SourceKey, new StatScaling { sourceStatId = sourceStatId, targetStatIds = targetStatIds, perPoint = perPoint });
        }

        public override void Remove(RewardContext context)
        {
            StatScalingModule scaling = context.Brain != null ? context.Brain.GetModule<StatScalingModule>() : null;
            if (scaling != null) scaling.Remove(context.SourceKey);
        }

        public override string Summarise()
        {
            return $"{(perPoint >= 0 ? "+" : "")}{perPoint:0.##} {string.Join(", ", targetStatIds)} per {sourceStatId}";
        }
    }
}
