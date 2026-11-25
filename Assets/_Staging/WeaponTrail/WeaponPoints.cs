using UnityEngine;

// The marker points on a weapon prefab (Weapon_Rig_Build.md, "Weapon authoring convention").
// Staging cut: only the trail ends and profile so far. WeaponRig will read the grips from here
// when it is built, and this moves into CrabSystem with it.
public class WeaponPoints : MonoBehaviour
{
    [Tooltip("Trail end nearest the hand: the VFX_Base empty.")]
    public Transform vfxBase;
    [Tooltip("Trail end at the point of the blade: the VFX_Tip empty.")]
    public Transform vfxTip;
    [Tooltip("This weapon's trail. Empty = the wielder's WeaponTrail default.")]
    public WeaponTrailProfile trail;

    private void Reset()
    {
        vfxBase = transform.Find("VFX_Base");
        vfxTip = transform.Find("VFX_Tip");
    }
}
