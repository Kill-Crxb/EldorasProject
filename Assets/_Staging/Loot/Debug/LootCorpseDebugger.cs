using UnityEngine;

// Diagnostic only: drop on any scene object while testing loot, delete when done. Once a second, for every dead
// monster with a LootModule, logs what the player's interaction detection sees: is the corpse interactable, how
// far away its brain is against its range, whether the player's overlap sphere hits its trigger, and what the
// player is currently targeting.

namespace CrabSystem
{
    public class LootCorpseDebugger : MonoBehaviour
    {
        [SerializeField] private float interval = 1f;

        private readonly Collider[] hits = new Collider[64];
        private float nextAt;

        void Update()
        {
            if (Time.time < nextAt) return;
            nextAt = Time.time + interval;

            ControllerBrain player = FindPlayer();
            if (player == null || player.Interaction == null) return;

            int hitCount = Physics.OverlapSphereNonAlloc(player.transform.position, 2f, hits, -1);
            foreach (LootModule loot in FindObjectsByType<LootModule>())
                Report(loot, player, hitCount);
        }

        private void Report(LootModule loot, ControllerBrain player, int hitCount)
        {
            ControllerBrain corpse = loot.GetComponentInParent<ControllerBrain>();
            if (corpse == null || corpse.Damage == null || !corpse.Damage.IsDead) return;

            InteractionSystem interaction = corpse.Interaction;
            float distance = Vector3.Distance(player.transform.position, corpse.transform.position);
            bool inSphere = InSphere(corpse, hitCount);
            string target = player.Interaction.CurrentTarget != null ? player.Interaction.CurrentTarget.Brain.EntityName : "none";

            Debug.Log($"[LootDebug] {corpse.EntityName}: interaction={(interaction != null)} interactable={interaction?.IsInteractable} " +
                      $"items={corpse.Inventory?.GetItemCount()} distance={distance:F2}/{interaction?.InteractionRange} " +
                      $"inPlayerSphere={inSphere} hitsTotal={hitCount} playerTarget={target} " +
                      $"corpseBrainPos={corpse.transform.position} playerBrainPos={player.transform.position}");
        }

        private bool InSphere(ControllerBrain corpse, int hitCount)
        {
            for (int i = 0; i < hitCount; i++)
                if (hits[i].GetComponentInParent<ControllerBrain>() == corpse) return true;
            return false;
        }

        private static ControllerBrain FindPlayer()
        {
            foreach (ControllerBrain brain in FindObjectsByType<ControllerBrain>())
                if (brain.IsPlayer) return brain;
            return null;
        }
    }
}
