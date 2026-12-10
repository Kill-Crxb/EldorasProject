// Anime leather wrap: a grip bound in a strap, drawn procedurally in object space so any handle mesh reads as
// wrapped with no UVs or texture.
//
//   wrap      a helix around Wrap Axis through Wrap Centre (both object space). Along the axis times Wraps per Unit,
//             plus the turn around it, gives a strap coordinate: its whole part is which strap, its fraction is
//             across the strap. Spiral: one strap family, each strap tucked under the next (Overlap shade). Cross:
//             two families wound opposite ways, over and under in a checker, the diamond of a tsuka-ito.
//   creases   a dark line at each strap edge (Crease), stepped hard for the flat look.
//   bulge     each strap tips the normal along the axis by where it is across the strap, so the toon terminator
//             breaks per strap instead of sweeping the handle as one cylinder.
//   highlight a thin lit band on each strap's upper edge, main light only.
//   grain     faint value noise, the only texture leather gets.
//
// Wrap Centre and Wrap Axis are the handle's own, per mesh: Tools > Leather > Fit Wrap To Handle sets them on the
// selected renderer's handle material from the slot's bounds (Longsword setup does it for the longsword).
//
// Lighting, passes and outline / cutout support are Crab/MetalStylised's (the shared toon equation).
//
// Unity 6 / URP 17.

Shader "Crab/LeatherWrap"
{
    Properties
    {
        _BaseColor ("Leather", Color) = (0.42, 0.26, 0.16, 1)
        _CreaseColor ("Crease (multiply)", Color) = (0.35, 0.3, 0.3, 1)
        _OverlapColor ("Overlap Shade (multiply)", Color) = (0.78, 0.74, 0.74, 1)
        [HDR] _HighlightColor ("Edge Highlight", Color) = (0.35, 0.3, 0.26, 1)

        [Header(Wrap)][Space(4)]
        [Enum(Spiral, 0, Cross, 1)] _WrapMode ("Wrap", Float) = 0
        _WrapAxis ("Wrap Axis (object)", Vector) = (0, 1, 0, 0)
        _WrapCentre ("Wrap Centre (object)", Vector) = (0, 0, 0, 0)
        _WrapDensity ("Wraps per Unit (along the axis)", Float) = 40
        _WrapStarts ("Strap Starts (straps wound side by side)", Range(1, 4)) = 1
        _WrapOffset ("Wrap Offset", Range(0, 1)) = 0

        [Header(Strap)][Space(4)]
        _CreaseWidth ("Crease Width (across the strap)", Range(0, 0.3)) = 0.06
        _LineSoftness ("Line Softness", Range(0.001, 0.1)) = 0.01
        _OverlapPosition ("Overlap Shade Reach", Range(0, 1)) = 0.3
        _StrapBulge ("Strap Bulge (normal tilt)", Range(0, 2)) = 0.6
        _HighlightWidth ("Edge Highlight Width", Range(0, 0.3)) = 0.08

        [Header(Grain)][Space(4)]
        _GrainScale ("Grain Scale (per unit)", Float) = 120
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0.12

        [Header(Shading)][Space(4)]
        _ShadeColor ("Shade Tint (multiply)", Color) = (0.55, 0.5, 0.55, 1)
        _ShadeThreshold ("Terminator Position", Range(-1, 1)) = 0
        _ShadeSoftness ("Terminator Softness", Range(0, 0.5)) = 0.015
        _Bands ("Tone Count (1 = two-tone)", Range(1, 6)) = 1
        _LightColorInfluence ("Light Color Influence", Range(0, 1)) = 0
        _ShadowStrength ("Cast Shadow Strength", Range(0, 1)) = 1
        _AdditionalLightScale ("Additional Light Scale", Range(0, 1)) = 0.25
        _IndirectMinColor ("Indirect Floor Color", Color) = (0.05, 0.05, 0.07, 1)
        _IndirectStrength ("Ambient Hue Pickup", Range(0, 1)) = 0.3

        _ObjectID ("Object ID (for edge lines)", Range(0, 1)) = 0
        _OccluderCutout ("Occluder Cutout (needs an OccluderCutout driver)", Range(0, 1)) = 1

        // Read by the shared lighting equation; leather is never a face and has no halftone.
        [HideInInspector] _IsFace ("Is Face", Float) = 0
        [HideInInspector] _FaceShadowLift ("Face Shadow Lift", Float) = 0.5
        [HideInInspector] _ShadowPosOffset ("Shadow Test Offset", Float) = 0
        [HideInInspector] _ShadowTexAmount ("Pattern Coverage", Float) = 0
        [HideInInspector] _ShadowTexSoftness ("Pattern Softness", Float) = 0
        [HideInInspector] _ShadowTexBlend ("Pattern Blend", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4  _BaseColor;
            half4  _CreaseColor;
            half4  _OverlapColor;
            half4  _HighlightColor;
            half   _WrapMode;
            float4 _WrapAxis;
            float4 _WrapCentre;
            float  _WrapDensity;
            half   _WrapStarts;
            half   _WrapOffset;
            half   _CreaseWidth;
            half   _LineSoftness;
            half   _OverlapPosition;
            half   _StrapBulge;
            half   _HighlightWidth;
            float  _GrainScale;
            half   _GrainStrength;
            half4  _ShadeColor;
            half   _ShadeThreshold;
            half   _ShadeSoftness;
            half   _Bands;
            half   _LightColorInfluence;
            half   _ShadowStrength;
            half   _AdditionalLightScale;
            half4  _IndirectMinColor;
            half   _IndirectStrength;
            half   _ObjectID;
            half   _OccluderCutout;
            half   _IsFace;
            half   _FaceShadowLift;
            float  _ShadowPosOffset;
            half   _ShadowTexAmount;
            half   _ShadowTexSoftness;
            half   _ShadowTexBlend;
        CBUFFER_END

        #include "Packages/com.crxb.crabsystem/Runtime/Rendering/Shaders/CrabOccluderCutout.hlsl"
        ENDHLSL

        // ---------------------------------------------------------------- lit
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LeatherVertex
            #pragma fragment LeatherFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.crxb.crabsystem/Runtime/Rendering/Shaders/CrabToonLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogCoord   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings LeatherVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x);
                float b = lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x);
                float c = lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x);
                float d = lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            // Where this pixel sits across the strap on top: 0 at one edge, 1 at the other.
            float StrapCoordinate(float3 positionOS, float3 axis)
            {
                float3 offset = positionOS - _WrapCentre.xyz;
                float along = dot(offset, axis);
                float3 side = abs(axis.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 u = normalize(cross(axis, side));
                float3 v = cross(axis, u);
                float turn = atan2(dot(offset, v), dot(offset, u)) / TWO_PI;

                float first = along * _WrapDensity + turn * _WrapStarts + _WrapOffset;
                if (_WrapMode < 0.5) return frac(first);

                // Cross: the second family winds the other way; a checker of the two says which lies on top.
                float second = along * _WrapDensity - turn * _WrapStarts + _WrapOffset;
                bool firstOnTop = fmod(abs(floor(first) + floor(second)), 2.0) < 0.5;
                return firstOnTop ? frac(first) : frac(second);
            }

            half4 LeatherFragment(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 axis = normalize(_WrapAxis.xyz + 1e-5);
                float strap = StrapCoordinate(IN.positionOS, axis);
                half edge = min(strap, 1.0 - strap);
                half crease = 1.0h - smoothstep(_CreaseWidth, _CreaseWidth + _LineSoftness, edge);
                half overlap = (1.0h - smoothstep(_OverlapPosition - _LineSoftness, _OverlapPosition + _LineSoftness, strap)) * (1.0h - crease);

                float3 axisWS = TransformObjectToWorldDir(axis, true);
                float3 normalWS = normalize(normalize(IN.normalWS) + axisWS * (strap - 0.5) * 2.0 * _StrapBulge);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                half grain = lerp(1.0h, ValueNoise(IN.positionOS * _GrainScale) * 2.0h, _GrainStrength);
                half3 albedo = _BaseColor.rgb * grain;
                albedo *= lerp(half3(1, 1, 1), _OverlapColor.rgb, overlap);
                albedo *= lerp(half3(1, 1, 1), _CreaseColor.rgb, crease);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half occlusion = 1.0h;

                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                    occlusion = ao.directAmbientOcclusion;
                #endif

                Light mainLight = GetMainLight();
                float4 shadowCoord = GetToonShadowCoord(IN.positionWS, mainLight.direction);

                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    mainLight.shadowAttenuation = MainLightRealtimeShadow(shadowCoord);
                #endif

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewWS;
                inputData.shadowCoord = shadowCoord;
                inputData.normalizedScreenSpaceUV = screenUV;

                half3 mainRamp = ToonLightContribution(mainLight, normalWS, occlusion, false);
                half3 directRamp = mainRamp;
                half4 shadowMask = half4(1, 1, 1, 1);
                uint lightCount = GetAdditionalLightsCount();

                LIGHT_LOOP_BEGIN(lightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS, shadowMask);
                    directRamp += ToonLightContribution(addLight, normalWS, occlusion, true);
                LIGHT_LOOP_END

                half3 colour = CompositeToon(albedo, _ShadeColor.rgb, directRamp, ToonAmbient());

                // The strap's upper edge catches the main light, only where it lands.
                half mainLit = saturate(max(max(mainRamp.r, mainRamp.g), mainRamp.b));
                half top = 1.0h - _CreaseWidth;
                half highlight = smoothstep(top - _HighlightWidth - _LineSoftness, top - _HighlightWidth, strap) * (1.0h - crease);
                colour += highlight * step(1e-4h, _HighlightWidth) * mainLit * _HighlightColor.rgb;

                colour = MixFog(colour, IN.fogCoord);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------- shadow caster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ShadowVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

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

                OUT.positionCS = positionCS;
                return OUT;
            }

            half4 ShadowFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------- depth only
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 DepthFragment(Varyings IN) : SV_Target
            {
                CrabOccluderCutout(IN.positionWS, IN.positionCS, _OccluderCutout);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------- depth normals
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFragment(Varyings IN) : SV_Target
            {
                CrabOccluderCutout(IN.positionWS, IN.positionCS, _OccluderCutout);
                return half4(normalize(IN.normalWS), _ObjectID);
            }
            ENDHLSL
        }
    }

    // No FallBack, same as FlatToon: a silent fallback hides compile errors.
}
