using System.Collections.Generic;
using UnityEngine;

// A Reach target (Quest_System.md §2.4): a trigger and a marker that are only on while the player's quests still
// need this spot. Off by default, so idle locations cost nothing. Scene data: each scene carries its own.

namespace CrabSystem
{
    [RequireComponent(typeof(SphereCollider))]
    public class QuestLocation : MonoBehaviour
    {
        [SerializeField] private string locationId;
        [Tooltip("Shown while a quest wants this spot. Empty for none.")]
        [SerializeField] private GameObject marker;

        private static readonly List<QuestLocation> all = new List<QuestLocation>();

        private Collider trigger;

        public string LocationId => locationId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => all.Clear();

        public static void RefreshAll(QuestSystem quests)
        {
            foreach (QuestLocation location in all) location.Refresh(quests);
        }

        void Awake()
        {
            trigger = GetComponent<Collider>();
            if (!trigger.isTrigger) Debug.LogError($"[QuestLocation] {name}'s collider must be a trigger.", this);
            Show(false);
        }

        void OnEnable() => all.Add(this);

        void OnDisable() => all.Remove(this);

        void OnTriggerEnter(Collider other)
        {
            ControllerBrain brain = other.GetComponentInParent<ControllerBrain>();
            if (brain == null || !brain.IsPlayer) return;

            brain.GetModule<QuestSystem>()?.Report(ObjectiveType.Reach, locationId);
        }

        private void Refresh(QuestSystem quests)
        {
            Show(quests.WantsLocation(locationId));
        }

        private void Show(bool show)
        {
            trigger.enabled = show;
            if (marker != null) marker.SetActive(show);
        }
    }
}
