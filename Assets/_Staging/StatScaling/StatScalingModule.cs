using System.Collections.Generic;
using UnityEngine;

// Cross stats (Racials_And_Specialisation.md §5, "X per Y"): while a StatScalingReward is held, each of its target
// stats gets perPoint × the source stat's value, kept up to date as the source moves. The derivation table can't do
// this because its source comes from the table entry, so a talent or trait registers its own source → rate → targets
// here under its reward key.
//
// Single pass on purpose: a change caused by this module's own contributions is not followed, so A-per-B plus
// B-per-A settles after one step instead of feeding itself.

namespace CrabSystem
{
    public class StatScaling
    {
        public string sourceStatId;
        public string[] targetStatIds;
        public float perPoint;
    }

    public class StatScalingModule : MonoBehaviour, IBrainModule
    {
        public bool IsEnabled { get; set; } = true;

        private StatSystem stats;
        private bool applying;

        private readonly Dictionary<string, StatScaling> bySourceKey = new();
        private readonly List<string> keys = new();

        public void Initialize(ControllerBrain brain)
        {
            stats = brain.GetModule<StatSystem>();
            if (stats == null)
            {
                Debug.LogError("[StatScalingModule] No StatSystem on this brain", this);
                return;
            }

            stats.OnStatChanged += HandleStatChanged;
        }

        public void UpdateModule() { }

        private void OnDestroy()
        {
            if (stats != null) stats.OnStatChanged -= HandleStatChanged;
        }

        // ---- Entry points ----

        public void Add(string sourceKey, StatScaling scaling)
        {
            if (stats == null || scaling == null || string.IsNullOrEmpty(sourceKey)) return;

            Remove(sourceKey);
            bySourceKey[sourceKey] = scaling;
            keys.Add(sourceKey);
            Evaluate(sourceKey, scaling);
        }

        public void Remove(string sourceKey)
        {
            if (stats == null || !bySourceKey.TryGetValue(sourceKey, out StatScaling scaling)) return;

            foreach (string target in scaling.targetStatIds)
            {
                if (!string.IsNullOrEmpty(target)) stats.RemoveContribution(target, sourceKey);
            }

            bySourceKey.Remove(sourceKey);
            keys.Remove(sourceKey);
        }

        // ---- Internals ----

        private void HandleStatChanged(string statId, float oldValue, float newValue)
        {
            if (applying) return;

            for (int i = 0; i < keys.Count; i++)
            {
                StatScaling scaling = bySourceKey[keys[i]];
                if (scaling.sourceStatId == statId) Evaluate(keys[i], scaling);
            }
        }

        private void Evaluate(string sourceKey, StatScaling scaling)
        {
            float amount = scaling.perPoint * stats.GetValue(scaling.sourceStatId);

            applying = true;
            foreach (string target in scaling.targetStatIds)
            {
                if (string.IsNullOrEmpty(target) || target == scaling.sourceStatId) continue;
                stats.AddContribution(target, sourceKey, amount);
            }
            applying = false;
        }
    }
}
