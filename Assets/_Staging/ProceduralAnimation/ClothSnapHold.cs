using System.Collections.Generic;
using CrabSystem;
using MagicaCloth2;
using UnityEngine;

// ClothSnapHold (staging)
//
// Attach to: a MagicaCloth object on a character model (BreastCloth, later hair).
//
// Snap holds the body on twos, but Magica simulates every frame, so each held-pose jump hit the cloth like a jolt
// and the bones moved between the body's keys (jitter, 2026-12-01). This holds the cloth bones on the same frames:
// Magica still simulates smoothly underneath, and the result is only shown when ProceduralPoseModule keys a pose.
//
// Runs on MagicaManager.OnPostSimulation, after Magica writes the bones. Magica restores them at the next early
// update, so the held values never feed back into the simulation.

[RequireComponent(typeof(MagicaCloth))]
public class ClothSnapHold : MonoBehaviour
{
    private readonly List<Transform> bones = new List<Transform>();
    private readonly List<Vector3> heldPosition = new List<Vector3>();
    private readonly List<Quaternion> heldRotation = new List<Quaternion>();
    private ProceduralPoseModule pose;
    private float lastKey = -1f;

    private void Awake()
    {
        MagicaCloth cloth = GetComponent<MagicaCloth>();
        foreach (Transform root in cloth.SerializeData.rootBones)
        {
            if (root == null) continue;
            bones.AddRange(root.GetComponentsInChildren<Transform>(true));
        }

        foreach (Transform bone in bones)
        {
            heldPosition.Add(bone.localPosition);
            heldRotation.Add(bone.localRotation);
        }
    }

    private void OnEnable()
    {
        MagicaManager.OnPostSimulation += Hold;
    }

    private void OnDisable()
    {
        MagicaManager.OnPostSimulation -= Hold;
    }

    private void Hold()
    {
        if (pose == null) pose = FindPose();
        if (pose == null) return;

        float weight = pose.SnapHoldWeight;
        if (weight <= 0f) return;

        float key = pose.SnapKeyCount;
        if (key != lastKey)
        {
            lastKey = key;
            Store();
            return;
        }

        for (int i = 0; i < bones.Count; i++)
        {
            Transform bone = bones[i];
            bone.localPosition = Vector3.Lerp(bone.localPosition, heldPosition[i], weight);
            bone.localRotation = Quaternion.Slerp(bone.localRotation, heldRotation[i], weight);
        }
    }

    private void Store()
    {
        for (int i = 0; i < bones.Count; i++)
        {
            heldPosition[i] = bones[i].localPosition;
            heldRotation[i] = bones[i].localRotation;
        }
    }

    private ProceduralPoseModule FindPose()
    {
        ControllerBrain brain = GetComponentInParent<ControllerBrain>();
        return brain != null ? brain.GetModule<ProceduralPoseModule>() : null;
    }
}
