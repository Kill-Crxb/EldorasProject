using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The runtime flipbook, as in Trümpler's sketch: run a profile's rig once, draw its density into an atlas of frames,
// and let every fire with that profile play the atlas. One bake per profile, shared, rebaked when the profile changes.
//
// The atlas holds raw density (flame minus erasers), not colour, so tones, thresholds and pixelation stay live on
// the material. Density is smooth and filtered, so a small frame still cuts to sharp edges.
//
// Looping: frame i blends the field at time i + N (weight 1 - i/N) with the field at time i (weight i/N). The last
// frame is then almost the field at N, which is what frame 0 shows, so the loop has no seam.

namespace CrabSystem
{
    public static class FlameFlipbook
    {
        private struct Baked
        {
            public RenderTexture atlas;
            public int version;
        }

        private const float WarmLifetimes = 2f;

        private static readonly Dictionary<FlameProfile, Baked> baked = new Dictionary<FlameProfile, Baked>();

        public static RenderTexture Get(FlameProfile profile, Material material)
        {
            if (baked.TryGetValue(profile, out Baked entry) && entry.version == profile.Version && entry.atlas != null && entry.atlas.IsCreated())
                return entry.atlas;

            if (entry.atlas != null) Release(entry.atlas);

            RenderTexture atlas = Bake(profile, material);
            baked[profile] = new Baked { atlas = atlas, version = profile.Version };
            return atlas;
        }

        private static RenderTexture Bake(FlameProfile profile, Material material)
        {
            int frames = profile.columns * profile.rows;
            int height = profile.frameSize;
            int width = Mathf.Max(8, Mathf.RoundToInt(height * profile.aspect));
            float step = 1f / profile.fps;

            var atlas = new RenderTexture(width * profile.columns, height * profile.rows, 0, RenderTextureFormat.RHalf)
            {
                name = $"FlameFlipbook_{profile.name}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            atlas.Create();

            Vector4[][] states = Simulate(profile, frames * 2, step, out int[] counts);
            var blobs = new Vector4[FlameShader.BlobSlots];
            var block = new MaterialPropertyBlock();
            var cmd = new CommandBuffer { name = "Flame flipbook" };
            profile.Write(block);

            cmd.SetRenderTarget(atlas);
            cmd.ClearRenderTarget(false, true, Color.clear);
            Graphics.ExecuteCommandBuffer(cmd);

            for (int i = 0; i < frames; i++)
            {
                float blend = i / (float)frames;
                int count = Append(states[i + frames], counts[i + frames], 1f - blend, blobs, 0);
                count = Append(states[i], counts[i], blend, blobs, count);

                block.SetVectorArray(FlameShader.Blobs, blobs);
                block.SetFloat(FlameShader.BlobCount, count);

                cmd.Clear();
                cmd.SetRenderTarget(atlas);
                cmd.SetViewport(new Rect(i % profile.columns * width, i / profile.columns * height, width, height));
                cmd.DrawProcedural(Matrix4x4.identity, material, FlameShader.DensityPass, MeshTopology.Triangles, 3, 1, block);
                Graphics.ExecuteCommandBuffer(cmd);
            }

            cmd.Release();
            return atlas;
        }

        private static Vector4[][] Simulate(FlameProfile profile, int frames, float step, out int[] counts)
        {
            var rig = new FlameRig(profile, 1);
            rig.Warm(profile.lifetime * WarmLifetimes, step);

            var states = new Vector4[frames][];
            counts = new int[frames];
            for (int i = 0; i < frames; i++)
            {
                states[i] = new Vector4[FlameRig.MaxFlames + FlameRig.MaxErasers];
                counts[i] = rig.Write(states[i], 0, 1f);
                rig.Step(step);
            }

            return states;
        }

        private static int Append(Vector4[] source, int count, float weight, Vector4[] target, int at)
        {
            for (int i = 0; i < count && at < target.Length; i++)
            {
                Vector4 blob = source[i];
                blob.w *= weight;
                target[at++] = blob;
            }

            return at;
        }

        private static void Release(RenderTexture atlas)
        {
            atlas.Release();
            Object.Destroy(atlas);
        }
    }
}
