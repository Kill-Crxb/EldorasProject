using System.Collections.Generic;
using UnityEngine;

// STAGING: feeds the head's direction to Crab/FlatToon materials with Use Face Shadow Map on,
// so the face shadow map knows where the light sits around the head. Put it on the model root
// (it travels with model swaps). Head Bone defaults to the Animator's humanoid head.
//
// Material instances, not a property block: the project's way for per-character values that
// change every frame (FaceAtlas, Skin Layers), and a block would drop the renderer out of the
// SRP Batcher. Only renderers whose material has the face map on get instanced. Play only:
// in edit mode the materials keep their defaults (head facing +Z).

namespace CrabSystem
{
    public class ToonHeadDirection : MonoBehaviour
    {
        private static readonly int ForwardId = Shader.PropertyToID("_HeadForwardWS");
        private static readonly int RightId = Shader.PropertyToID("_HeadRightWS");
        private const string FaceMapKeyword = "_FACE_SHADOW_MAP";

        [SerializeField] private Transform headBone;

        [Tooltip("The head bone's local axis that points out of the face.")]
        [SerializeField] private Vector3 forwardAxis = Vector3.forward;

        [Tooltip("The head bone's local axis that points to the character's right.")]
        [SerializeField] private Vector3 rightAxis = Vector3.right;

        private readonly List<Material> materials = new List<Material>();
        private Vector3 lastForward;
        private Vector3 lastRight;

        private void Awake()
        {
            if (headBone == null) headBone = FindHumanoidHead();

            if (headBone == null)
            {
                Debug.LogError($"{name}: ToonHeadDirection has no head bone", this);
                enabled = false;
                return;
            }

            Collect();
        }

        private void LateUpdate()
        {
            Vector3 forward = headBone.TransformDirection(forwardAxis);
            Vector3 right = headBone.TransformDirection(rightAxis);

            if (forward == lastForward && right == lastRight) return;

            lastForward = forward;
            lastRight = right;

            for (int i = 0; i < materials.Count; i++)
            {
                materials[i].SetVector(ForwardId, forward);
                materials[i].SetVector(RightId, right);
            }
        }

        private Transform FindHumanoidHead()
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return null;
            return animator.GetBoneTransform(HumanBodyBones.Head);
        }

        private void Collect()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (!UsesFaceMap(renderers[i].sharedMaterials)) continue;

                Material[] instances = renderers[i].materials;

                for (int m = 0; m < instances.Length; m++)
                    if (instances[m] != null && instances[m].IsKeywordEnabled(FaceMapKeyword)) materials.Add(instances[m]);
            }

            if (materials.Count == 0)
                Debug.LogError($"{name}: ToonHeadDirection found no material with Use Face Shadow Map on", this);
        }

        private static bool UsesFaceMap(Material[] shared)
        {
            for (int i = 0; i < shared.Length; i++)
                if (shared[i] != null && shared[i].IsKeywordEnabled(FaceMapKeyword)) return true;

            return false;
        }

        // Picks the head bone's local axes that best match the character's forward and right in
        // its current pose. Run it with the character standing facing its root's forward.
        [ContextMenu("Detect Axes From Root")]
        private void DetectAxes()
        {
            if (headBone == null) headBone = FindHumanoidHead();
            if (headBone == null) return;

#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(this, "Detect Head Axes");
#endif
            forwardAxis = ClosestLocalAxis(transform.forward);
            rightAxis = ClosestLocalAxis(transform.right);
        }

        private Vector3 ClosestLocalAxis(Vector3 worldDirection)
        {
            Vector3 local = headBone.InverseTransformDirection(worldDirection);
            Vector3 size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));

            if (size.x >= size.y && size.x >= size.z) return new Vector3(Mathf.Sign(local.x), 0f, 0f);
            if (size.y >= size.z) return new Vector3(0f, Mathf.Sign(local.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(local.z));
        }
    }
}
