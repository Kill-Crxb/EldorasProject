// Ground fog shells. One grid mesh is drawn _LayerCount times; SV_InstanceID is
// the layer. Each layer sits at terrain height + layer * thickness and shows
// only where the density field beats a threshold that rises with height, so
// thin fog hugs the ground and thick patches billow up through the top layers.
// Placement data (_FogCentre, heightmap, density texture) comes from
// GroundFogRenderer through a property block; look tuning lives here.

Shader "Crab/GroundFog"
{
    Properties
    {
        [Header(Shells)]
        [IntRange] _LayerCount ("Layer Count", Range(4, 48)) = 20
        _Thickness ("Thickness (m)", Range(0.25, 3)) = 1.5
        _BaseOffset ("Base Offset (m)", Float) = 0

        [Header(Density)]
        _NoiseScale ("Noise Scale (1 per m)", Float) = 0.04
        _Warp ("Warp", Range(0, 4)) = 1.5
        _Wind ("Wind (xy m per s)", Vector) = (1.5, 0.5, 0, 0)
        _Coverage ("Coverage Threshold", Range(0, 1)) = 0.4
        _Billow ("Billow (threshold rise to top)", Range(0, 1)) = 0.3
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.08
        _Dither ("Layer Dither", Range(0, 2)) = 1
        _Bands ("Posterise Bands (0 off)", Range(0, 8)) = 0
        _Opacity ("Opacity", Range(0, 1)) = 0.85

        [Header(Shading)]
        _LitColor ("Lit Color", Color) = (0.86, 0.84, 0.80, 1)
        _ShadeColor ("Shade Color", Color) = (0.38, 0.38, 0.40, 1)
        _LightTint ("Light Colour Influence", Range(0, 1)) = 0.5
        _BottomShade ("Bottom Layer Light", Range(0, 1)) = 0.35
        _SelfShadow ("Self Shadow Strength", Float) = 4
        _SelfShadowReach ("Self Shadow Reach (m)", Float) = 3
        _LitThreshold ("Lit Threshold", Range(0, 1)) = 0.5
        _LitSoftness ("Lit Softness", Range(0.001, 0.5)) = 0.15

        [Header(Stir  needs a DisplacementMap in the scene)]
        _StirCarve ("Stir Carve", Range(0, 1)) = 0.6
        _StirPush ("Stir Push (m)", Float) = 1
        _StirSwirl ("Stir Swirl (turns as it fades, sign = way)", Range(-2, 2)) = 0.5

        [Header(Terrain Mask  height from GroundFogRenderer Height Cap Anchor)]
        [ToggleUI] _HeightCapOn ("Height Cap", Float) = 0
        _HeightCap ("Max Ground Height (m above anchor)", Float) = 30
        _HeightCapFade ("Height Fade (m)", Float) = 8
        [ToggleUI] _SlopeMaskOn ("Slope Mask", Float) = 0
        _MaxSlope ("Max Slope (deg)", Range(0, 90)) = 35
        _SlopeFade ("Slope Fade (deg)", Range(0.1, 45)) = 10

        [Header(Fades)]
        _SoftDistance ("Soft Contact (m)", Float) = 1.5
        _NearFade ("Camera Near Fade (m)", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GroundFog"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _LayerCount;
                float _Thickness;
                float _BaseOffset;
                float _NoiseScale;
                float _Warp;
                float4 _Wind;
                float _Coverage;
                float _Billow;
                float _EdgeSoftness;
                float _Dither;
                float _Bands;
                float _Opacity;
                half4 _LitColor;
                half4 _ShadeColor;
                float _LightTint;
                float _BottomShade;
                float _SelfShadow;
                float _SelfShadowReach;
                float _LitThreshold;
                float _LitSoftness;
                float _SoftDistance;
                float _NearFade;
                float _StirCarve;
                float _StirPush;
                float _StirSwirl;
                float _HeightCapOn;
                float _HeightCap;
                float _HeightCapFade;
                float _SlopeMaskOn;
                float _MaxSlope;
                float _SlopeFade;
            CBUFFER_END

            #include "Assets/_Staging/Displacement/CrabDisplacement.hlsl"
            #include "Assets/_Staging/GroundFog/FogNoise.hlsl"
            #include "Assets/_Staging/GroundFog/FogTerrain.hlsl"

            // Set per draw by GroundFogRenderer.
            TEXTURE2D(_FogDensityTex);  SAMPLER(sampler_FogDensityTex);
            TEXTURE2D(_FogHeightTex);   SAMPLER(sampler_FogHeightTex);
            float4 _FogCentre;          // xyz snapped centre, w half extent
            float4 _FogTerrainOrigin;   // xyz terrain origin
            float4 _FogTerrainSize;     // xyz terrain size, w heightmap resolution
            float _FogCapBaseY;         // world Y the height cap is measured from

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float layer01 : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float mask : TEXCOORD3;
            };

            float2 FogUV(float2 xz)
            {
                return (xz - _FogCentre.xz) / (2.0 * _FogCentre.w) + 0.5;
            }

            float SampleDensity(float2 xz)
            {
                return SAMPLE_TEXTURE2D_LOD(_FogDensityTex, sampler_FogDensityTex, FogUV(xz), 0).r;
            }

            Varyings vert(Attributes v, uint instanceID : SV_InstanceID)
            {
                Varyings o = (Varyings)0;

                float layer01 = (instanceID + 0.5) / _LayerCount;
                float2 xz = _FogCentre.xz + (v.positionOS.xz - 0.5) * 2.0 * _FogCentre.w;
                float2 ground = FogTerrainSample(TEXTURE2D_ARGS(_FogHeightTex, sampler_FogHeightTex), xz, _FogTerrainOrigin.xyz, _FogTerrainSize);
                float y = ground.x + _BaseOffset + layer01 * _Thickness;

                // Tested on the ground, not the shell, so the whole column fades together.
                float2 maskOn = float2(_HeightCapOn, _SlopeMaskOn);
                o.mask = FogTerrainMask(float2(ground.x - _FogCapBaseY, ground.y), _HeightCap, _HeightCapFade, _MaxSlope, _SlopeFade, maskOn);

                o.positionWS = float3(xz.x, y, xz.y);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.layer01 = layer01;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Movers and attack waves push the fog aside and thin it (CrabDisplacement.hlsl).
                float amount;
                float2 pushed = FogStirRead(i.positionWS.xz, _StirPush, _StirSwirl, amount);
                float density = SampleDensity(pushed) - amount * _StirCarve;

                // Masked ground (too high or too steep) eats the density, so patches
                // shrink with clean edges rather than going see-through.
                density -= 1.0 - i.mask;

                // Per-pixel jitter of the threshold by about one layer hides the
                // stair-steps between shells at low camera angles.
                float dither = (FogIGN(i.positionCS.xy) - 0.5) * _Dither / _LayerCount;
                float threshold = _Coverage + i.layer01 * _Billow + dither;
                float shape = saturate((density - threshold) / _EdgeSoftness);
                float bands = max(_Bands, 1.0);
                shape = lerp(shape, round(shape * bands) / bands, step(0.5, _Bands));

                // Most of each shell is empty. Drop those pixels before the shadow, self-shadow
                // and depth reads, which are most of the cost across 20-odd layers of overdraw.
                clip(shape - 1e-3);

                // Shadow coord per fragment, and the overload with the distance fade
                // (same trap as the grass shader).
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1));

                float towardSun = SampleDensity(i.positionWS.xz + light.direction.xz * _SelfShadowReach);
                float selfShadow = saturate((towardSun - density) * _SelfShadow);
                float heightLight = lerp(_BottomShade, 1.0, i.layer01);
                float lit = light.shadowAttenuation * (1.0 - selfShadow) * heightLight;
                float toon = smoothstep(_LitThreshold - _LitSoftness, _LitThreshold + _LitSoftness, lit);

                half3 litColor = _LitColor.rgb * lerp(half3(1, 1, 1), light.color, _LightTint);
                half3 color = lerp(_ShadeColor.rgb, litColor, toon);
                color = MixFog(color, i.fogFactor);

                // The fog doesn't write depth, so reading the scene depth here is safe.
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragEye = -TransformWorldToView(i.positionWS).z;
                float soft = saturate((sceneEye - fragEye) / max(_SoftDistance, 1e-3));
                float near = saturate(fragEye / max(_NearFade, 1e-3));

                float2 edgeUV = abs(FogUV(i.positionWS.xz) - 0.5) * 2.0;
                float edgeFade = 1.0 - smoothstep(0.7, 1.0, max(edgeUV.x, edgeUV.y));

                // Per-layer alpha chosen so a column filled through every layer
                // reaches _Opacity, whatever the layer count.
                float layerAlpha = 1.0 - pow(1.0 - min(_Opacity, 0.999), 1.0 / _LayerCount);
                float alpha = shape * layerAlpha * soft * near * edgeFade;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
