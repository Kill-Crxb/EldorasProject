using CrabSystem;
using UnityEngine;

// Debugger for StealthSystem / StealthFade (staging). Drop on any object in the scene. Shows the local player's S,
// hidden, and the _Fade and _Chameleon actually sitting in Probe's property block, so a silent stealth can be told
// apart from a stealth that is writing values the shader isn't showing.

public class StealthDebugger : MonoBehaviour
{
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int ChameleonId = Shader.PropertyToID("_Chameleon");

    [Tooltip("Any renderer on the character using Skin Layers. Empty = the first one found on the local player.")]
    [SerializeField] private Renderer probe;

    private MaterialPropertyBlock block;

    private void OnGUI()
    {
        StealthSystem stealth = StealthSystem.Local;
        if (stealth == null)
        {
            GUI.Label(new Rect(10, 10, 400, 22), "Stealth: no StealthSystem.Local");
            return;
        }

        string text = $"S {stealth.Stealth:0.00}   hidden {stealth.HiddenFrom(0f):0.00}";

        if (probe == null) probe = FindProbe(stealth);

        if (probe != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            probe.GetPropertyBlock(block);
            text += $"   {probe.name}   block {probe.HasPropertyBlock()}   _Fade {block.GetFloat(FadeId):0.00}   _Chameleon {block.GetFloat(ChameleonId):0.00}";
        }

        GUI.Label(new Rect(10, 10, 700, 22), text);
    }

    // Same search as StealthFade, from the entity root. Wants _Chameleon too, so it lands on Skin Layers and not the
    // face atlas, which only has _Fade.
    private static Renderer FindProbe(StealthSystem stealth)
    {
        ControllerBrain brain = stealth.GetComponentInParent<ControllerBrain>();
        Transform root = brain != null && brain.EntityRoot != null ? brain.EntityRoot : stealth.transform.root;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null && m.HasProperty(ChameleonId)) return r;
            }
        }
        return null;
    }
}
