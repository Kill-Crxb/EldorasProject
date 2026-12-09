// STAGING: bakes the face shadow map that Crab/FlatToon reads with Use Face Shadow Map.
//
// Paint a set of black and white masks in face UV space, white = lit, one per light angle,
// with the light on the CHARACTER'S RIGHT: the first mask lit from straight ahead, the last
// from straight behind (or as far round as you paint), evenly spaced in between. Name them so
// they sort in that order (Face_00, Face_15, Face_30 ...). Masks with "_deep" in the name are
// a second set for the darker inner shadow, painted the same way.
//
// Select every mask, then Tools > Toon > Bake Face Shadow Map. Each mask becomes a signed
// distance field and, per texel, the angle where it turns from lit to shadow is interpolated
// between the two masks either side. Written next to the first mask as <name>_FaceShadow.png:
//   R  switch angle, 0 ahead .. 1 last mask     G  R mirrored (light on the left)
//   B  same for the _deep set (1 if none)       A  B mirrored
// The mirror assumes the face UVs are symmetric about U = 0.5.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CrabSystem
{
    public static class ToonFaceShadowBaker
    {
        const string DeepTag = "_deep";

        [MenuItem("Tools/Toon/Bake Face Shadow Map")]
        static void Bake()
        {
            List<string> paths = SelectedPaths();
            List<string> firstPaths = paths.FindAll(p => !IsDeep(p));
            List<string> deepPaths = paths.FindAll(IsDeep);

            if (firstPaths.Count < 2)
            {
                Debug.LogError("[ToonFaceShadowBaker] Select at least two face masks (front-lit first, by name order).");
                return;
            }

            int width;
            int height;
            List<float[]> first = LoadFields(firstPaths, out width, out height);

            if (first == null)
                return;

            float[] firstThreshold = Thresholds(first, width * height);
            float[] deepThreshold = Filled(width * height, 1f);

            if (deepPaths.Count >= 2)
            {
                int deepWidth;
                int deepHeight;
                List<float[]> deep = LoadFields(deepPaths, out deepWidth, out deepHeight);

                if (deep == null)
                    return;

                if (deepWidth != width || deepHeight != height)
                {
                    Debug.LogError("[ToonFaceShadowBaker] The _deep masks must be the same size as the others.");
                    return;
                }

                deepThreshold = Thresholds(deep, width * height);
            }

            string outputPath = Write(firstPaths[0], firstThreshold, deepThreshold, width, height);
            Debug.Log("[ToonFaceShadowBaker] Wrote " + outputPath + " from " + firstPaths.Count + " masks (" + deepPaths.Count + " deep).");
        }

        static List<string> SelectedPaths()
        {
            UnityEngine.Object[] selected = Selection.GetFiltered(typeof(Texture2D), SelectionMode.Assets);
            List<string> paths = new List<string>(selected.Length);

            for (int i = 0; i < selected.Length; i++)
                paths.Add(AssetDatabase.GetAssetPath(selected[i]));

            paths.Sort(string.CompareOrdinal);
            return paths;
        }

        static bool IsDeep(string path)
        {
            return Path.GetFileNameWithoutExtension(path).IndexOf(DeepTag, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static List<float[]> LoadFields(List<string> paths, out int width, out int height)
        {
            width = 0;
            height = 0;
            List<float[]> fields = new List<float[]>(paths.Count);

            for (int i = 0; i < paths.Count; i++)
            {
                int maskWidth;
                int maskHeight;
                bool[] lit = ToonSDFBaker.LoadMask(paths[i], out maskWidth, out maskHeight);

                if (lit == null)
                    return null;

                if (i > 0 && (maskWidth != width || maskHeight != height))
                {
                    Debug.LogError("[ToonFaceShadowBaker] " + paths[i] + " is a different size from the first mask.");
                    return null;
                }

                width = maskWidth;
                height = maskHeight;
                fields.Add(ToonSDFBaker.SignedDistance(lit, width, height));
            }

            return fields;
        }

        static float[] Thresholds(List<float[]> fields, int count)
        {
            float[] thresholds = new float[count];

            for (int i = 0; i < count; i++)
                thresholds[i] = Threshold(fields, i);

            return thresholds;
        }

        // The light angle, 0..1 across the mask set, where texel i turns dark. Between the last
        // mask it is lit in and the first it isn't, the two signed distances place the switch.
        static float Threshold(List<float[]> fields, int i)
        {
            int last = fields.Count - 1;

            if (fields[0][i] <= 0f)
                return 0f;

            for (int k = 0; k < last; k++)
            {
                float lit = fields[k][i];
                float next = fields[k + 1][i];

                if (next > 0f)
                    continue;

                float t = lit / (lit - next);
                return (k + t) / last;
            }

            return 1f;
        }

        static float[] Filled(int count, float value)
        {
            float[] values = new float[count];

            for (int i = 0; i < count; i++)
                values[i] = value;

            return values;
        }

        static string Write(string firstPath, float[] firstThreshold, float[] deepThreshold, int width, int height)
        {
            Color32[] pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    int mirrored = y * width + (width - 1 - x);
                    pixels[i] = new Color32(ToByte(firstThreshold[i]), ToByte(firstThreshold[mirrored]), ToByte(deepThreshold[i]), ToByte(deepThreshold[mirrored]));
                }
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels32(pixels);
            result.Apply();

            string name = Path.GetFileNameWithoutExtension(firstPath);
            string outputPath = Path.Combine(Path.GetDirectoryName(firstPath), name + "_FaceShadow.png").Replace("\\", "/");
            File.WriteAllBytes(outputPath, result.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(result);

            AssetDatabase.ImportAsset(outputPath, ImportAssetOptions.ForceUpdate);
            ToonSDFBaker.ApplyImportSettings(outputPath);
            return outputPath;
        }

        static byte ToByte(float value)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}
