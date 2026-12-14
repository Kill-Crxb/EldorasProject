using UnityEngine;

// Property ids for Crab/ModelledFire. The blob array is always set at full length: the first SetVectorArray fixes
// its size for the block's lifetime.

namespace CrabSystem
{
    public static class FlameShader
    {
        public const int BlobSlots = 128;
        public const int DensityPass = 1;

        public static readonly int FlameA = Shader.PropertyToID("_FlameA");
        public static readonly int FlameB = Shader.PropertyToID("_FlameB");
        public static readonly int FlameC = Shader.PropertyToID("_FlameC");
        public static readonly int EraserA = Shader.PropertyToID("_EraserA");
        public static readonly int EraserB = Shader.PropertyToID("_EraserB");
        public static readonly int CoreColor = Shader.PropertyToID("_CoreColor");
        public static readonly int BodyColor = Shader.PropertyToID("_BodyColor");
        public static readonly int RimColor = Shader.PropertyToID("_RimColor");
        public static readonly int Steps = Shader.PropertyToID("_Steps");
        public static readonly int Glow = Shader.PropertyToID("_Glow");
        public static readonly int PixelCells = Shader.PropertyToID("_PixelCells");
        public static readonly int Flip = Shader.PropertyToID("_Flip");
        public static readonly int Source = Shader.PropertyToID("_Source");
        public static readonly int Billboard = Shader.PropertyToID("_Billboard");
        public static readonly int Lean = Shader.PropertyToID("_Lean");
        public static readonly int TimeOffset = Shader.PropertyToID("_TimeOffset");
        public static readonly int Atlas = Shader.PropertyToID("_Atlas");
        public static readonly int Blobs = Shader.PropertyToID("_Blobs");
        public static readonly int BlobAxes = Shader.PropertyToID("_BlobAxes");
        public static readonly int BlobCount = Shader.PropertyToID("_BlobCount");
    }
}
