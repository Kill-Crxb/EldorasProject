using UnityEngine;

// A small trigger in the Sky Clouds Bay: the player stepping in swaps the sky to this pad's take (empty = clear sky).
// The sky keeps that take after they leave, anywhere in the facility.

namespace CrabSystem
{
    [RequireComponent(typeof(BoxCollider))]
    public class SkyCloudPad : MonoBehaviour
    {
        [Tooltip("The take this pad puts in the sky. Empty = clear the sky.")]
        [SerializeField] private SkyCloudProfile take;

        void Awake()
        {
            if (!GetComponent<BoxCollider>().isTrigger) Debug.LogError($"[SkyCloudPad] {name}'s collider must be a trigger.", this);
        }

        void OnTriggerEnter(Collider other)
        {
            ControllerBrain brain = other.GetComponentInParent<ControllerBrain>();
            if (brain == null || !brain.IsLocal) return;

            if (SkyClouds.Current == null)
            {
                Debug.LogError("[SkyCloudPad] No SkyClouds in the scene.", this);
                return;
            }

            SkyClouds.Current.Use(take);
        }
    }
}
