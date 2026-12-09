// Anime gem shell: the facets. Transparent, drawn as two materials on the same renderer so the
// inside can sit between them:
//
//   queue 2998  Gem_<Type>_Back   Cull Front, writes depth and stencil bit 64: the far wall
//   queue 2999  inside            Crab/GemInterior, cloud slices and crack faces (GemLook builds them)
//   queue 3000  Gem_<Type>        Cull Back: the near facets, see-through on a clear gem
//
// The back faces' depth hides any inside face behind the far wall; their stencil keeps the inside
// within the gem's outline. GemSetupTool makes both materials per gem type.
//
// Facets: one flat tone per facet (mesh imported with flat normals: Normals = Calculate, Smoothing
// Angle 0), slid by the view along a seeded axis. Glints flash a whole facet; a few facets twinkle.
// Seed and quality come from GemLook through the renderer value (CrabGemCommon.hlsl).
//
// Unity 6 / URP 17.

Shader "Crab/Gem"
{
    Properties
    {
        [Header(Colour)][Space(4)]
        _DeepColor ("Deep", Color) = (0.35, 0.02, 0.08, 1)
        _MidColor ("Mid", Color) = (0.85, 0.08, 0.2, 1)
        _LightColor ("Light", Color) = (1, 0.55, 0.6, 1)

        [Header(Seed Variation)][Space(4)]
        _HueJitter ("Hue Jitter (degrees)", Range(0, 60)) = 15
        _SatJitter ("Saturation Jitter", Range(0, 0.5)) = 0.15
        _ValJitter ("Value Jitter", Range(0, 0.5)) = 0.15

        [Header(Facets)][Space(4)]
        _FacetTones ("Facet Tones", Range(2, 6)) = 4
        _Shimmer ("View Shimmer", Range(0, 2)) = 0.6
        _ToneBias ("Tone Bias (dark to light)", Range(-1, 1)) = 0.1
        _FacingBoost ("Facing Facet Boost", Range(0, 1)) = 0.3
        _BackTone ("Back Facet Tone", Range(0, 1)) = 0.6

        [Header(Transparency)][Space(4)]
        _Opacity ("Opacity", Range(0, 1)) = 0.4

        [Header(Light)][Space(4)]
        _ShadeColor ("Shade Tint", Color) = (0.75, 0.72, 0.85, 1)
        _ShadeStrength ("Shade Strength", Range(0, 1)) = 0.4
        _Terminator ("Terminator", Range(-1, 1)) = -0.1
        _TerminatorSoftness ("Terminator Softness", Range(0.001, 0.5)) = 0.05
        _GlintSize ("Glint Size", Range(0, 0.3)) = 0.08
        _GlintColor ("Glint Color", Color) = (1, 1, 1, 1)
        _RimWidth ("Rim Width", Range(0, 1)) = 0.15
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.5

        [Header(Sparkle)][Space(4)]
        _SparkleAmount ("Sparkling Facets", Range(0, 1)) = 0.15
        _SparkleSpeed ("Sparkle Speed", Range(0, 10)) = 2
        [HDR] _SparkleColor ("Sparkle Color", Color) = (2, 2, 2, 1)

        [Header(Preview (renderer without GemLook))][Space(4)]
        _PreviewSeed ("Seed", Float) = 1
        _PreviewCloud ("Cloudiness", Range(0, 15)) = 0
        _PreviewCracks ("Cracks", Range(0, 3)) = 0

        [Header(Back or Front (GemSetupTool sets these))][Space(4)]
        [Toggle] _BackFace ("Back Faces", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(Off, 0, On, 1)] _ZWrite ("Z Write", Float) = 0
        _StencilRef ("Stencil Ref", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil Pass", Float) = 0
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
            half4 _DeepColor;
            half4 _MidColor;
            half4 _LightColor;
            half  _HueJitter;
            half  _SatJitter;
            half  _ValJitter;
            half  _FacetTones;
            half  _Shimmer;
            half  _ToneBias;
            half  _FacingBoost;
            half  _BackTone;
            half  _Opacity;
            half4 _ShadeColor;
            half  _ShadeStrength;
            half  _Terminator;
            half  _TerminatorSoftness;
            half  _GlintSize;
            half4 _GlintColor;
            half  _RimWidth;
            half  _RimStrength;
            half  _SparkleAmount;
            half  _SparkleSpeed;
            half4 _SparkleColor;
            float _PreviewSeed;
            half  _PreviewCloud;
            half  _PreviewCracks;
            half  _BackFace;
        CBUFFER_END

        GemValue ReadGem()
        {
            return ReadGemValue(_PreviewSeed, _PreviewCloud, _PreviewCracks);
        }
        ENDHLSL

        Pass
        {
            Name "Gem"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite [_ZWrite]
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref [_StencilRef]
                WriteMask 64
                Comp Always
                Pass [_StencilPass]
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GemVertex
            #pragma fragment GemFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "CrabGemPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            float4 ShadowVertex(Attributes IN) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirWS));

                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                return positionCS;
            }

            half4 ShadowFragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    // No FallBack, same as FlatToon: a silent fallback hides compile errors.
}
