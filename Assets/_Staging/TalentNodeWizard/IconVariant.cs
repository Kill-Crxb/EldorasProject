using UnityEngine;

// A recoloured copy of an icon (Talent_Node_Wizard.md §7), e.g. the tier-two look of an upgrade node. The game reads
// only `baked`, a plain sprite; the source and settings are kept so the node wizard can reopen, tweak and rebake it,
// and a repainted source updates every variant with Rebake all.

namespace CrabSystem
{
    [CreateAssetMenu(fileName = "IconVariant_", menuName = "CrabSystem/Talents/Icon Variant")]
    public class IconVariant : ScriptableObject
    {
        public Sprite source;
        public string suffix;

        [Range(-180f, 180f)] public float hue;
        [Range(0f, 2f)] public float saturation = 1f;
        [Range(0f, 2f)] public float brightness = 1f;
        [Range(0f, 2f)] public float contrast = 1f;
        public Color tint = Color.white;
        [Range(0f, 1f)] public float tintStrength;

        public Sprite baked;
    }
}
