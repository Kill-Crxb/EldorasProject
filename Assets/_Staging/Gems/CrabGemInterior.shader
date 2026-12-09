// The inside of a gem: real faces drawn between the gem's back and front facets (see Crab/Gem).
// GemLook builds them as child renderers carrying the gem's renderer value.
//
// Cloud (default): a stack of slices through the gem, the way the fog draws its shells. Each slice
// faces the camera, so the stack never shows as lines, and cuts the gems' own 3D noise
// (GemNoise.asset, same channels as VolumeFogNoise) with the fog's recipe: Perlin to Worley by
// Puffiness, detail eroding the edge, cloudiness as coverage. Painted flat: lit or shade by one
// self-shadow tap toward the light, an edge line where the slice crosses the cloud's border.
// LOD: one slice through the centre at a distance, up to the mesh's slice count as the gem fills
// the screen. Unused slices collapse to nothing in the vertex shader.
//
// Cracks (_GEM_CRACKS): one quad per crack, placed here from the seed. A faint sheet with a
// jagged outline and a bright border, flashing where it mirrors the light into the eye.
//
// Stencil bit 64 (written by the back facets) keeps every face inside the gem's outline; the back
// facets' depth hides anything past the far wall; an ellipsoid fitted to the gem trims the rest.
//
// Mesh (GemLook builds it from the gem's bounds; the same for cloud and cracks): one quad per slice
// or crack, every vertex at the gem centre. uv0 corner (-1..1); uv1 (index, count, radius); uv2 gem
// extents; uv3 gem centre. All object space.
//
// Unity 6 / URP 17.

Shader "Crab/GemInterior"
{
    Properties
    {
        [Toggle(_GEM_CRACKS)] _Cracks ("Crack Faces", Float) = 0

        [Header(Noise)][Space(4)]
        [NoScaleOffset] _GemNoise ("Gem Noise (3D, Tools > Gems > Bake Gem Noise)", 3D) = "" {}
        _NoiseScale ("Noise Scale", Range(0.1, 4)) = 1.2

        [Header(Cloud)][Space(4)]
        _Puffiness ("Puffiness", Range(0, 1)) = 0.6
        _DetailErode ("Detail Erode", Range(0, 1)) = 0.35
        _CloudOpacity ("Cloud Opacity (whole stack)", Range(0, 1)) = 0.85
        _CloudColor ("Cloud Lit", Color) = (1, 1, 1, 1)
        _CloudShadeColor ("Cloud Shade", Color) = (0.72, 0.74, 0.88, 1)
        _CloudEdgeColor ("Cloud Edge Line (alpha = strength)", Color) = (1, 1, 1, 0.5)
        _EdgeBand ("Edge Line Width", Range(0, 0.2)) = 0.03
        _SelfShadow ("Self Shadow Reach", Range(0, 0.5)) = 0.12
        _LodStart ("More Slices From (share of screen height)", Range(0, 1)) = 0.05
        _LodFull ("All Slices At", Range(0.01, 1)) = 0.45

        [Header(Cracks)][Space(4)]
        _CrackTint ("Sheet (alpha = opacity)", Color) = (0.9, 0.95, 1, 0.2)
        _CrackColor ("Border", Color) = (1, 1, 1, 1)
        _CrackSize ("Size (share of gem radius)", Range(0.1, 1.5)) = 0.6
        _CrackBorder ("Border Width", Range(0, 0.3)) = 0.06
        _CrackJag ("Jaggedness", Range(0, 0.8)) = 0.45
        _FlashSize ("Flash Size", Range(0, 1)) = 0.2
        [HDR] _FlashColor ("Flash Color", Color) = (2, 2, 2, 1)

        [Header(Preview (renderer without GemLook))][Space(4)]
        _PreviewSeed ("Seed", Float) = 1
        _PreviewCloud ("Cloudiness", Range(0, 15)) = 8
        _PreviewCracks ("Cracks", Range(0, 3)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-1"
        }

        Pass
        {
            Name "GemInterior"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref 64
                ReadMask 64
                Comp Equal
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InteriorVertex
            #pragma fragment InteriorFragment

            #pragma shader_feature_local _GEM_CRACKS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "CrabGemCommon.hlsl"

            TEXTURE3D(_GemNoise); SAMPLER(sampler_GemNoise);

            CBUFFER_START(UnityPerMaterial)
                half  _NoiseScale;
                half  _Puffiness;
                half  _DetailErode;
                half  _CloudOpacity;
                half4 _CloudColor;
                half4 _CloudShadeColor;
                half4 _CloudEdgeColor;
                half  _EdgeBand;
                half  _SelfShadow;
                half  _LodStart;
                half  _LodFull;
                half4 _CrackTint;
                half4 _CrackColor;
                half  _CrackSize;
                half  _CrackBorder;
                half  _CrackJag;
                half  _FlashSize;
                half4 _FlashColor;
                float _PreviewSeed;
                half  _PreviewCloud;
                half  _PreviewCracks;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 corner     : TEXCOORD0;
                float4 slice      : TEXCOORD1;
                float3 extents    : TEXCOORD2;
                float3 centre     : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float2 corner     : TEXCOORD3;
                float3 extents    : TEXCOORD4;
                float3 centre     : TEXCOORD5;
                half   sliceAlpha : TEXCOORD6;
                half   index      : TEXCOORD7;
                half   fog        : TEXCOORD8;
            };

            GemValue ReadGem()
            {
                return ReadGemValue(_PreviewSeed, _PreviewCloud, _PreviewCracks);
            }

            // Cloud slice: all four corners sit at the gem centre; the quad is spread here, facing the
            // camera, at its depth in the stack. Slices past the LOD count collapse to one point.
            Varyings SliceVertex(Attributes IN, Varyings OUT)
            {
                float3 centreWS = TransformObjectToWorld(IN.positionOS.xyz);
                float scaleWS = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float radiusWS = IN.slice.z * scaleWS;
                float3 toCentre = centreWS - _WorldSpaceCameraPos;
                float dist = max(length(toCentre), 1e-3);

                float share = radiusWS * UNITY_MATRIX_P._m11 / (unity_OrthoParams.w > 0.5 ? 1.0 : dist);
                float t = saturate((share - _LodStart) / max(_LodFull - _LodStart, 1e-3));
                float count = IN.slice.y;
                float active = max(1.0, round(lerp(1.0, count, t)));

                float3 forward = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz : toCentre / dist;
                float3 right = normalize(cross(abs(forward.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), forward));
                float3 up = cross(forward, right);

                float depth = ((IN.slice.x + 0.5) / active) * 2.0 - 1.0;
                float3 positionWS = centreWS + forward * depth * radiusWS + (right * IN.corner.x + up * IN.corner.y) * radiusWS;
                float hidden = step(active, IN.slice.x);
                positionWS = lerp(positionWS, centreWS, hidden);

                OUT.positionWS = positionWS;
                OUT.positionOS = TransformWorldToObject(positionWS);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = -forward;

                // Each slice's share of the stack's opacity, so fewer slices look as dense as many.
                OUT.sliceAlpha = 1.0 - pow(1.0 - _CloudOpacity, 1.0 / active);
                return OUT;
            }

            // Crack face: placed from the seed, so the mesh is the same quad stack as the cloud.
            // A plane through a point near the centre, sized off the gem; cracks past the gem's
            // count collapse to one point.
            Varyings CrackVertex(Attributes IN, Varyings OUT)
            {
                GemValue gem = ReadGem();
                uint slot = SLOT_CRACK + (uint)IN.slice.x * 6u;
                float3 planeNormal = normalize(SeededVector(gem.seed, slot) + 1e-4);
                float3 centre = IN.centre + SeededVector(gem.seed, slot + 3u) * IN.extents * 0.4;
                float3 tangent = normalize(cross(abs(planeNormal.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), planeNormal));
                float3 bitangent = cross(planeNormal, tangent);

                float size = IN.slice.z * _CrackSize;
                float3 positionOS = centre + (tangent * IN.corner.x + bitangent * IN.corner.y) * size;
                positionOS = lerp(positionOS, IN.centre, step(gem.cracks, IN.slice.x));

                OUT.positionOS = positionOS;
                OUT.positionWS = TransformObjectToWorld(positionOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(planeNormal);
                OUT.sliceAlpha = 1.0;
                return OUT;
            }

            Varyings InteriorVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                OUT.corner = IN.corner;
                OUT.extents = IN.extents;
                OUT.centre = IN.centre;
                OUT.index = IN.slice.x;

                #if defined(_GEM_CRACKS)
                    OUT = CrackVertex(IN, OUT);
                #else
                    OUT = SliceVertex(IN, OUT);
                #endif

                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half CloudShape(float3 p, float3 offset)
            {
                half4 noise = SAMPLE_TEXTURE3D_LOD(_GemNoise, sampler_GemNoise, p * _NoiseScale + offset, 0);
                return lerp(noise.r, noise.b, _Puffiness) - noise.g * _DetailErode * 0.3;
            }

            half4 CloudFragment(Varyings IN, GemValue gem, Light mainLight)
            {
                float3 offset = SeededVector(gem.seed, SLOT_CLOUD) * 20.0;
                half threshold = 1.0 - gem.cloud * 0.85;
                half shape = CloudShape(IN.positionOS, offset);
                clip(shape - threshold);

                float3 lightOS = normalize(TransformWorldToObjectDir(mainLight.direction));
                half lit = step(CloudShape(IN.positionOS + lightOS * _SelfShadow, offset), threshold);
                half edge = step(shape, threshold + _EdgeBand);

                half3 colour = lerp(_CloudShadeColor.rgb, _CloudColor.rgb, lit);
                colour = lerp(colour, _CloudEdgeColor.rgb, edge * _CloudEdgeColor.a);
                half alpha = lerp(IN.sliceAlpha, max(IN.sliceAlpha, _CloudEdgeColor.a), edge);
                return half4(colour, alpha);
            }

            half4 CrackFragment(Varyings IN, GemValue gem, Light mainLight)
            {
                float3 offset = SeededVector(gem.seed, SLOT_CLOUD + (uint)IN.index * 3u + 40u) * 20.0;
                half4 noise = SAMPLE_TEXTURE3D_LOD(_GemNoise, sampler_GemNoise, IN.positionOS * _NoiseScale * 2.0 + offset, 0);
                half limit = 1.0 - _CrackJag * noise.g;
                half radius = length(IN.corner);
                clip(limit - radius);

                float3 viewWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 halfWS = normalize(mainLight.direction + viewWS);
                half flash = step(1.0 - _FlashSize, abs(dot(normalize(IN.normalWS), halfWS)));
                half border = step(limit - _CrackBorder, radius);

                half3 colour = lerp(_CrackTint.rgb, _CrackColor.rgb, border);
                colour = lerp(colour, _FlashColor.rgb, flash);
                half alpha = max(_CrackTint.a, max(border, flash));
                return half4(colour, alpha);
            }

            half4 InteriorFragment(Varyings IN) : SV_Target
            {
                // Trim to an ellipsoid a little past the gem's box faces (1.4 reaches most of the way
                // into square cuts' corners); stencil and back-face depth do the rest.
                float3 inGem = (IN.positionOS - IN.centre) / max(IN.extents, 1e-3);
                clip(1.4 - dot(inGem, inGem));

                GemValue gem = ReadGem();
                Light mainLight = GetMainLight();

                #if defined(_GEM_CRACKS)
                    half4 result = CrackFragment(IN, gem, mainLight);
                #else
                    half4 result = CloudFragment(IN, gem, mainLight);
                #endif

                result.rgb = MixFog(result.rgb, IN.fog);
                return result;
            }
            ENDHLSL
        }
    }

    // No FallBack, same as FlatToon: a silent fallback hides compile errors.
}
