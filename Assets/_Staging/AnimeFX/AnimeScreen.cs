using UnityEngine;

// What the screen effects ask of the frame this moment, read by AnimeScreenFeature. One writer per channel: the
// ImpactFrame writes the impact, SpeedLines the lines, ColourWash the wash, PunchIn the zoom. Whoever plays last
// sets the focus (the hit point) and the subjects (the fighters, drawn into a mask so a wash or an impact frame can
// tell them from the background; pixels with a character Object ID count too, as in ToonOutlinePost).
//
// Screen effects are view effects (Juice.md §5): only the local player's hits and dodges should write here.

namespace CrabSystem
{
    public enum ImpactLook
    {
        None,
        Invert,
        Ink,
        Negative,
        Red,
        White,
        Black
    }

    public enum LinesLook
    {
        None,
        Focus,
        Speed
    }

    public enum WashLook
    {
        None,
        Flat,
        Duotone,
        Radial
    }

    public static class AnimeScreen
    {
        public static Vector3 Focus;
        public static Renderer[] Subjects;

        public static ImpactLook Impact;
        public static Color Ink = Color.black;
        public static Color Paper = Color.white;

        public static LinesLook Lines;
        public static Color LinesColour = Color.white;
        public static float LinesCount = 80f;
        public static float LinesInner = 0.3f;
        public static float LinesSeed;
        public static Vector3 LinesDirection = Vector3.right;
        public static bool LinesBehind;

        public static WashLook Wash;
        public static Color WashColour = Color.red;
        public static Color WashColourB = Color.black;
        public static float WashAmount;
        public static float WashRadius;

        public static float Zoom = 1f;
        public static float ZoomFollow = 0.5f;
        public static Vector2 ZoomNudge;

        public static bool Active => Impact != ImpactLook.None || Lines != LinesLook.None || Wash != WashLook.None || Zoom > 1.0001f;

        public static bool NeedsMask => Impact != ImpactLook.None || Wash != WashLook.None || LinesBehind;

        public static void Aim(AnimeHit hit)
        {
            Focus = hit.point;
            Subjects = hit.subjects;
        }
    }
}
