using UnityEngine;

// Names a world object for Interact objectives: a lever, a shrine, a chest. Put it on the object (or a parent). An
// NPC or corpse without one is matched on its archetype id instead.

namespace CrabSystem
{
    public class QuestTarget : MonoBehaviour
    {
        [SerializeField] private string targetId;

        public string TargetId => targetId;

        public static string IdOf(GameObject target, ControllerBrain brain)
        {
            QuestTarget tag = target.GetComponentInParent<QuestTarget>();
            if (tag != null) return tag.TargetId;
            if (brain == null || brain.Identity == null) return null;
            return brain.Identity.ArchetypeId;
        }
    }
}
