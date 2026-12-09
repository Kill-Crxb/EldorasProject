// Comparison port of a YouTuber's Blender crystal (crystal.blend, material "crystal", EEVEE), node for
// node, so the two can be judged side by side. Unlit: every colour is painted, nothing is lit.
//
//   body     Generated Z gradient  ⊕dodge  ( facing ramp  ⊕soft light  smooth-Voronoi cells )
//   lines    (F1 − smooth F1) of a Voronoi in camera space → thin cell-edge lines, dodged and added: the
//            crystal's faceted pattern. Camera space makes it read as inside: it stays with the view while
//            the stone turns through it. Here it's camera space relative to the gem's centre, so moving
//            the camera doesn't swim it.
//   shine    reflection-vector Z cut into stripes, doubled where they cross the cell lines; reflection
//            ramp ×9 multiplying toward purple at some angles
//   see-thru Transparent BSDF tinted by a camera-space Voronoi, mixed in by a second facing ramp
//
// Blender blend modes (dodge, soft light, multiply, add) are reproduced with Blender's own formulas.
// Coordinates: Blender is Z up, so Unity (x, y, z) is read as Blender (x, z, y). Camera space matches.
// Back faces draw first (Blender: backface culling off), so the far side glows through the front.
// Not ported: the grease-pencil line art outline and the compositor bloom (use URP Bloom with HDR;
// the cell lines go to 2.0 so they bloom). Clarity scales the see-through for light backgrounds.
//
// Per gem: the seed (GemLook) moves every Voronoi so no two match. Per gem type (one material each,
// GemSetupTool): Hue Shift and Saturation turn the blue design into the type's colour.
//
// Unity 6 / URP 17.

Shader "Crab/GemStylised"
{
    Properties
    {
        _HueShift ("Hue Shift (0 = blue)", Range(0, 1)) = 0
        _Saturation ("Saturation", Range(0, 2)) = 1
        _HueJitter ("Seed Hue Jitter (degrees)", Range(0, 60)) = 10

        [Header(Body)][Space(4)]
        _GradientLow ("Gradient Low", Color) = (0, 0.255, 1, 1)
        _GradientHigh ("Gradient High", Color) = (0.462, 1, 0.991, 1)
        _CellLow ("Cells Low", Color) = (0.031, 0.141, 0.839, 1)
        _CellHigh ("Cells High", Color) = (0.638, 1, 0.965, 1)
        _CellScale ("Cell Scale", Float) = 3.9
        _FacingLow ("Facing Low", Color) = (0.034, 0.201, 0.687, 1)
        _FacingHigh ("Facing High", Color) = (0.597, 1, 0.965, 1)
        _SoftLight ("Soft Light Mix", Range(0, 1)) = 0.774
        _GradientDodge ("Gradient Dodge", Range(0, 1)) = 0.574
        _FakeLight ("Fake Light Rotation (Blender Euler)", Vector) = (0, -4.191, -0.448, 0)

        [Header(Cell Lines)][Space(4)]
        _LineColor ("Line", Color) = (0.417, 1, 0.99, 1)
        _LineScale ("Line Cell Scale", Float) = 2.5
        _LineSmooth ("Line Smoothness (thickness)", Range(0, 1)) = 0.08
        _LineThreshold ("Line Threshold", Range(0, 0.1)) = 0.007
        _LineDodge ("Line Dodge", Range(0, 1)) = 0.755
        _LineAdd ("Line Add", Range(0, 1)) = 0.7

        [Header(Shine)][Space(4)]
        _StripeColor ("Stripe", Color) = (0.446, 0.959, 1, 1)
        _StripeAdd ("Stripe Add", Range(0, 1)) = 0.8
        _StripeCrossAdd ("Stripe x Line Add", Range(0, 1)) = 0.503
        _TintColor ("Angle Tint", Color) = (0.645, 0.024, 1, 1)
        _TintStrength ("Angle Tint Strength", Range(0, 20)) = 9

        [Header(See Through)][Space(4)]
        _Clarity ("Clarity (1 = as in Blender)", Range(0, 1)) = 0.35
        _ClearLow ("Clear Tint Low", Color) = (0.016, 0.295, 0.72, 1)
        _ClearHigh ("Clear Tint High", Color) = (0.125, 1, 1, 1)
        _ClearScale ("Clear Cell Scale", Float) = 4.9
        _ClearMin ("Clear Amount Min", Range(0, 1)) = 0.098
        _ClearMax ("Clear Amount Max", Range(0, 1)) = 0.772

        [Header(Preview (renderer without GemLook))][Space(4)]
        _PreviewSeed ("Seed", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "CrabGemCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half  _HueShift;
            half  _Saturation;
            half  _HueJitter;
            half4 _GradientLow;
            half4 _GradientHigh;
            half4 _CellLow;
            half4 _CellHigh;
            float _CellScale;
            half4 _FacingLow;
            half4 _FacingHigh;
            half  _SoftLight;
            half  _GradientDodge;
            float4 _FakeLight;
            half4 _LineColor;
            float _LineScale;
            half  _LineSmooth;
            half  _LineThreshold;
            half  _LineDodge;
            half  _LineAdd;
            half4 _StripeColor;
            half  _StripeAdd;
            half  _StripeCrossAdd;
            half4 _TintColor;
            half  _TintStrength;
            half4 _ClearLow;
            half4 _ClearHigh;
            float _ClearScale;
            half  _ClearMin;
            half  _ClearMax;
            float _PreviewSeed;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionOS : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalOS   : TEXCOORD2;
            float3 normalWS   : TEXCOORD3;
            float3 cameraPos  : TEXCOORD4;
            half   fog        : TEXCOORD5;
        };

        // Unity (x, y, z) → Blender (x, z, y): Blender is Z up.
        float3 ToBlender(float3 v)
        {
            return v.xzy;
        }

        // Blender Mapping node (Point): scale, rotate (Euler XYZ), then translate.
        float3 Mapping(float3 v, float3 location, float3 euler, float3 scale)
        {
            v *= scale;
            float3 s = sin(euler);
            float3 c = cos(euler);
            v = float3(v.x, c.x * v.y - s.x * v.z, s.x * v.y + c.x * v.z);
            v = float3(c.y * v.x + s.y * v.z, v.y, -s.y * v.x + c.y * v.z);
            v = float3(c.z * v.x - s.z * v.y, s.z * v.x + c.z * v.y, v.z);
            return v + location;
        }

        // Blender Color Ramp, two stops. Ease and B-spline both read as a smoothstep at two stops.
        half3 Ramp(half t, half p0, half3 c0, half p1, half3 c1, half smooth)
        {
            half f = saturate((t - p0) / max(p1 - p0, 1e-4));
            f = lerp(f, f * f * (3.0 - 2.0 * f), smooth);
            return lerp(c0, c1, f);
        }

        // Blender Layer Weight, Facing output at Blend 0.5.
        half Facing(float3 normal, float3 incoming)
        {
            return 1.0 - abs(dot(normal, incoming));
        }

        // Blender mix blend modes, colour, with factor.
        half3 Dodge(half3 a, half3 b, half factor)
        {
            half3 divisor = 1.0 - factor * b;
            half3 result = min(a / max(divisor, 1e-4), 1.0);
            return lerp(result, 1.0, step(divisor, 0.0) * step(1e-6, a));
        }

        half3 SoftLight(half3 a, half3 b, half factor)
        {
            half3 screen = 1.0 - (1.0 - b) * (1.0 - a);
            return (1.0 - factor) * a + factor * ((1.0 - a) * b * a + a * screen);
        }

        half3 Multiply(half3 a, half3 b, half factor)
        {
            return a * (1.0 - factor + factor * b);
        }

        // Blender's colour-to-float: luminance.
        half Luma(half3 c)
        {
            return dot(c, half3(0.2126, 0.7152, 0.0722));
        }

        struct Cells
        {
            float f1;
            float smoothF1;
            half value;
        };

        // Blender Voronoi, 3D, Euclidean, randomness 1, as F1 and Smooth F1 in one pass.
        // value is the smooth-blended cell colour read as luminance, as the ramps get it in Blender.
        Cells Voronoi(float3 p, half smoothness, uint seed)
        {
            int3 baseCell = (int3)floor(p);
            float3 local = frac(p);
            Cells result;
            result.f1 = 8.0;
            result.smoothF1 = 8.0;
            result.value = 0.0;
            half k = max(smoothness, 1e-4);

            for (int z = -1; z <= 1; z++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        int3 offset = int3(x, y, z);
                        int3 cell = baseCell + offset;
                        float3 feature = float3(GemRand3(seed, cell), GemRand3(seed ^ 0x1111u, cell), GemRand3(seed ^ 0x2222u, cell));
                        float dist = length(float3(offset) + feature - local);
                        half3 colour = half3(GemRand3(seed ^ 0x3333u, cell), GemRand3(seed ^ 0x4444u, cell), GemRand3(seed ^ 0x5555u, cell));

                        half h = smoothstep(0.0, 1.0, 0.5 + 0.5 * (result.smoothF1 - dist) / k);
                        half correction = k * h * (1.0 - h);
                        result.smoothF1 = lerp(result.smoothF1, dist, h) - correction;
                        result.value = lerp(result.value, Luma(colour), h) - correction / (1.0 + 3.0 * k);
                        result.f1 = min(result.f1, dist);
                    }
                }
            }
            return result;
        }

        // Random Smoothness group: 3D noise, scale 5, ramped to 0.046..0.339.
        half RandomSmoothness(float3 p, uint seed)
        {
            p *= 5.0;
            int3 i = (int3)floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(GemRand3(seed, i), GemRand3(seed, i + int3(1, 0, 0)), f.x);
            float b = lerp(GemRand3(seed, i + int3(0, 1, 0)), GemRand3(seed, i + int3(1, 1, 0)), f.x);
            float c = lerp(GemRand3(seed, i + int3(0, 0, 1)), GemRand3(seed, i + int3(1, 0, 1)), f.x);
            float d = lerp(GemRand3(seed, i + int3(0, 1, 1)), GemRand3(seed, i + int3(1, 1, 1)), f.x);
            half noise = lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            return Ramp(noise, 0.407, 0.046, 1.0, 0.339, 0.0).r;
        }

        Varyings StylisedVertex(Attributes IN)
        {
            Varyings OUT = (Varyings)0;
            OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
            OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
            OUT.positionOS = IN.positionOS.xyz;
            OUT.normalOS = IN.normalOS;
            OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);

            // Camera coordinates relative to the gem's centre: the lines stay with the view while the
            // gem turns, without swimming when the camera moves.
            float3 centreWS = TransformObjectToWorld(float3(0, 0, 0));
            OUT.cameraPos = TransformWorldToView(OUT.positionWS) - TransformWorldToView(centreWS);
            OUT.fog = ComputeFogFactor(OUT.positionCS.z);
            return OUT;
        }

        half4 StylisedFragment(Varyings IN) : SV_Target
        {
            GemValue gem = ReadGemValue(_PreviewSeed, 0, 0);
            float3 seedOffset = SeededVector(gem.seed, SLOT_CLOUD) * 20.0;

            float3 objectCoords = ToBlender(IN.positionOS);
            float3 viewWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
            float3 incoming = ToBlender(viewWS);
            float3 normalWS = normalize(IN.normalWS);
            float3 reflection = ToBlender(reflect(-viewWS, normalWS));

            // Generated Z gradient. Generated runs 0..1 over the object's box; the crystal is ~1 unit
            // tall and centred, so object Z + 0.5 stands in.
            float3 generated = objectCoords + 0.5;
            half gradientT = Mapping(generated, float3(0, 0, -0.19), float3(0, -0.37, 0), 1.0).z;
            half3 gradient = Ramp(gradientT, 0.35, _GradientLow.rgb, 0.75, _GradientHigh.rgb, 1.0);

            // Soft cells on object coordinates, their smoothness varying over the stone.
            Cells cells = Voronoi(objectCoords * _CellScale + seedOffset, RandomSmoothness(objectCoords, gem.seed), gem.seed);
            half3 cellColour = Ramp(cells.value, 0.189, _CellLow.rgb, 1.0, _CellHigh.rgb, 0.0);

            // Fake light: Layer Weight facing on the object normal rotated by the group's mapping.
            float3 fakeNormal = normalize(Mapping(ToBlender(normalize(IN.normalOS)), 0.0, _FakeLight.xyz, 1.0));
            half facing = Facing(fakeNormal, incoming);
            half3 facingColour = Ramp(facing, 0.056, _FacingLow.rgb, 0.639, _FacingHigh.rgb, 0.0);

            half3 colour = SoftLight(facingColour, cellColour, _SoftLight);
            colour = Dodge(colour, gradient, _GradientDodge);

            // Cell lines: F1 minus smooth F1 is zero inside a cell and rises at its edges.
            float3 lineCoords = Mapping(IN.cameraPos, float3(0.07, -0.34, -0.685), float3(0, 0, -6.315), 1.0);
            Cells lines = Voronoi(lineCoords * _LineScale + seedOffset * 0.37, _LineSmooth, gem.seed ^ 0x77u);
            half lineT = (lines.f1 - lines.smoothF1) / 1.08;
            half cellLine = step(_LineThreshold, lineT);
            half3 lineColour = _LineColor.rgb * cellLine;
            colour = Dodge(colour, lineColour, _LineDodge);

            // Angle tint: reflection ramp ×9 multiplying toward purple.
            float3 tintVector = Mapping(reflection, float3(0, 0, -1), float3(0, -1.808, 1.096), 1.0);
            half tintT = (tintVector.x + tintVector.y + tintVector.z) / 3.0;
            half tintFactor = Ramp(tintT, 0.0, 0.0, 1.0, 1.0, 1.0).r * _TintStrength;
            colour = Multiply(colour, _TintColor.rgb, tintFactor);

            // Stripes: reflection Z in bands, doubled where they cross the cell lines.
            half stripeT = Mapping(reflection, 0.0, float3(0, -0.332, 0), 4.0).z;
            half stripe = (stripeT >= 0.222 && stripeT < 0.439) || (stripeT >= 0.512 && stripeT < 0.593) ? 1.0 : 0.0;
            half3 stripeColour = _StripeColor.rgb * stripe;
            half3 stripes = stripeColour + _StripeCrossAdd * (stripeColour * cellLine * 2.0);
            colour += _StripeAdd * stripes;
            colour += _LineAdd * lineColour;

            // See-through: transparent BSDF tinted by camera-space cells, mixed in by a facing ramp.
            Cells clear = Voronoi(IN.cameraPos * _ClearScale + seedOffset * 0.61, 0.09, gem.seed ^ 0x99u);
            half3 clearTint = Ramp(clear.value, 0.323, _ClearLow.rgb, 1.0, _ClearHigh.rgb, 1.0);
            half clearAmount = lerp(_ClearMin, _ClearMax, saturate(facing / 0.123));

            // Hue: the material's gem colour, plus the seed's small jitter.
            half3 hsv = RgbToHsv(max(colour, 0.0));
            hsv.x = frac(hsv.x + _HueShift + (GemRand(gem.seed, SLOT_HUE) - 0.5) * _HueJitter / 180.0);
            hsv.y = saturate(hsv.y * _Saturation);
            colour = HsvToRgb(hsv);

            // Mix shader: emission × (1 − amount) over the background × tint × amount. Premultiplied
            // blend; the tint is averaged to one transmission value.
            half3 emitted = colour * (1.0 - clearAmount);
            half alpha = 1.0 - clearAmount * Luma(clearTint);
            emitted = MixFog(emitted, IN.fog);
            return half4(emitted, alpha);
        }
        ENDHLSL

        // Back faces first, as in Blender with backface culling off: the far side glows through the front.
        // URP draws a renderer's passes in tag order, SRPDefaultUnlit before UniversalForward.
        Pass
        {
            Name "GemStylisedBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StylisedVertex
            #pragma fragment StylisedFragment
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {
            Name "GemStylisedFront"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StylisedVertex
            #pragma fragment StylisedFragment
            #pragma multi_compile_fog
            ENDHLSL
        }
    }

    // No FallBack, same as FlatToon: a silent fallback hides compile errors.
}
