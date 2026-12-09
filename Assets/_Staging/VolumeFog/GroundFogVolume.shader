// The shell ground fog (Crab/GroundFog), raymarched in 3D. Same density field (the shells'
// compute, published by GroundFogRenderer), same threshold-rising-with-height rule, same
// toon lighting - but sampled continuously along each view ray instead of on stacked sheets,
// so there are no layer lines from any angle and the camera can walk into it.
// Assign to VolumeFogFeature; keep GroundFogRenderer running with Draw Shells off.
// The fog's noise (scale, warp, wind) is still tuned on the shells' material, since the
// shells' compute makes the field; everything about the look is here.
//
// Opacity keeps the shells' meaning: a column straight down through the full Thickness
// reaches it. Looking across the fog, the path through it is longer, so it reads thicker -
// that is the 3D part.

Shader "Crab/GroundFogVolume"
{
    Properties
    {
        [Header(Volume)]
        _Thickness ("Thickness (m)", Range(0.25, 12)) = 3
        _BaseOffset ("Base Offset (m)", Float) = 0
        _MaxDistance ("Max Distance (m)", Float) = 120
        [IntRange] _Steps ("Steps", Range(8, 128)) = 48
        _StepCurve ("Step Curve (above 1 packs steps near the camera)", Range(1, 3)) = 1.5
        _Jitter ("Step Jitter (grain vs banding)", Range(0, 1)) = 0.5
        _BlurRadius ("Smoothing (march texels, 0 off)", Range(0, 4)) = 1.5
        _DepthAware ("Depth Awareness (low ignores grass, high keeps silhouettes)", Range(1, 50)) = 15
        _ClearRadius ("Camera Clear Radius (m)", Float) = 1
        _ClearFade ("Camera Clear Fade (m)", Float) = 6
        _PlayerClear ("Player Clear (needs OccluderCutout)", Range(0, 1)) = 0.5

        [Header(Density)]
        _Coverage ("Coverage Threshold", Range(0, 1)) = 0
        _Billow ("Billow (threshold rise to top)", Range(0, 1)) = 1
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.08
        _Bands ("Posterise Bands (0 off)", Range(0, 8)) = 0
        _Opacity ("Opacity (straight down through the full Thickness)", Range(0, 1)) = 0.85

        [Header(Shading)]
        _LitColor ("Lit Color", Color) = (0.86, 0.84, 0.80, 1)
        _ShadeColor ("Shade Color", Color) = (0.38, 0.38, 0.40, 1)
        _LightTint ("Light Colour Influence", Range(0, 1)) = 0.5
        _BottomShade ("Bottom Layer Light", Range(0, 1)) = 0.35
        _SelfShadow ("Self Shadow Strength", Float) = 4
        _SelfShadowReach ("Self Shadow Reach (m)", Float) = 3
        _LitThreshold ("Lit Threshold", Range(0, 1)) = 0.5
        _LitSoftness ("Lit Softness", Range(0.001, 0.5)) = 0.15
        _SceneFog ("Scene Fog Blend", Range(0, 1)) = 1

        [Header(Stir  needs a DisplacementMap in the scene)]
        _StirCarve ("Stir Carve", Range(0, 1)) = 0.6
        _StirPush ("Stir Push (m)", Float) = 1
        _StirSwirl ("Stir Swirl (turns as it fades, sign = way)", Range(-2, 2)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" }
        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Staging/VolumeFog/VolumeFogCommon.hlsl"

        float _Thickness;
        float _BaseOffset;
        float _MaxDistance;
        float _Steps;
        float _StepCurve;
        float _Jitter;
        float _ClearRadius;
        float _ClearFade;
        float _PlayerClear;
        float _Coverage;
        float _Billow;
        float _EdgeSoftness;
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
        float _SceneFog;
        float _StirCarve;
        float _StirPush;
        float _StirSwirl;
        ENDHLSL

        // ------------------------------------------------------------- march
        Pass
        {
            Name "GroundFogVolumeMarch"

            HLSLPROGRAM
            #pragma vertex FullscreenVert
            #pragma fragment FragMarch
            #pragma target 4.5

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.crxb.crabsystem/Runtime/Rendering/Shaders/CrabOccluderCutout.hlsl"
            #include "Assets/_Staging/Displacement/CrabDisplacement.hlsl"
            #include "Assets/_Staging/GroundFog/FogTerrain.hlsl"

            // Published by GroundFogRenderer (the same names its shells read).
            TEXTURE2D(_FogDensityTex);  SAMPLER(sampler_FogDensityTex);
            TEXTURE2D(_FogHeightTex);   SAMPLER(sampler_FogHeightTex);
            float4 _FogCentre;          // xyz snapped centre, w half extent (0 = not running)
            float4 _FogTerrainOrigin;   // xyz terrain origin
            float4 _FogTerrainSize;     // xyz terrain size, w heightmap resolution

            float2 FogUV(float2 xz)
            {
                return (xz - _FogCentre.xz) / (2.0 * _FogCentre.w) + 0.5;
            }

            float SampleDensity(float2 xz)
            {
                return SAMPLE_TEXTURE2D_LOD(_FogDensityTex, sampler_FogDensityTex, FogUV(xz), 0).r;
            }

            // The shells' shading, per sample: shadow map, one self-shadow tap across the field
            // toward the sun, and light rising with height, through one toon threshold.
            half3 ShadeSample(float3 p, float h01, float density, Light light, half3 litColor)
            {
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                float towardSun = SampleDensity(p.xz + light.direction.xz * _SelfShadowReach);
                float selfShadow = saturate((towardSun - density) * _SelfShadow);
                float lit = shadow * (1.0 - selfShadow) * lerp(_BottomShade, 1.0, h01);
                float toon = smoothstep(_LitThreshold - _LitSoftness, _LitThreshold + _LitSoftness, lit);
                return lerp(_ShadeColor.rgb, litColor, toon);
            }

            // Out: rgb fog colour premultiplied, a transmittance.
            float4 FragMarch(FullscreenVaryings i) : SV_Target
            {
                if (_FogCentre.w <= 0.0)
                    return float4(0.0, 0.0, 0.0, 1.0);

                float3 origin = _WorldSpaceCameraPos;
                float3 rd;
                float sceneDist;
                SceneRay(i.uv, rd, sceneDist);

                float yMin = _FogTerrainOrigin.y + _BaseOffset;
                float yMax = _FogTerrainOrigin.y + _FogTerrainSize.y + _BaseOffset + _Thickness;
                float2 span = RaySlab(origin.y, rd.y, yMin, yMax);
                float tStart = max(span.x, 0.0);
                float tEnd = min(min(span.y, sceneDist), _MaxDistance);
                if (tEnd <= tStart)
                    return float4(0.0, 0.0, 0.0, 1.0);

                Light light = GetMainLight();
                half3 litColor = _LitColor.rgb * lerp(half3(1.0, 1.0, 1.0), light.color, _LightTint);

                // Extinction per metre at full shape, so a column through the whole Thickness
                // reaches Opacity, as the shells did.
                float extinction = -log(1.0 - min(_Opacity, 0.999)) / _Thickness;
                float bands = max(_Bands, 1.0);

                float jitter = lerp(0.5, InterleavedGradientNoise(i.positionCS.xy, 0), _Jitter);
                float spanLength = tEnd - tStart;
                float transmittance = 1.0;
                float3 scatter = 0.0;
                float weightedT = 0.0;

                [loop]
                for (int s = 0; s < (int)_Steps; s++)
                {
                    float a = pow(saturate((s + jitter) / _Steps), _StepCurve);
                    float b = pow(saturate((s + 1.0 + jitter) / _Steps), _StepCurve);
                    float t = tStart + a * spanLength;
                    float dt = (b - a) * spanLength;
                    float3 p = origin + rd * t;

                    float ground = FogTerrainHeight(TEXTURE2D_ARGS(_FogHeightTex, sampler_FogHeightTex), p.xz, _FogTerrainOrigin.xyz, _FogTerrainSize) + _BaseOffset;
                    float h01 = (p.y - ground) / _Thickness;
                    if (h01 < 0.0 || h01 > 1.0)
                        continue;

                    float stir;
                    float2 pushed = FogStirRead(p.xz, _StirPush, _StirSwirl, stir);
                    float density = SampleDensity(pushed) - stir * _StirCarve;
                    float shape = saturate((density - _Coverage - h01 * _Billow) / _EdgeSoftness);
                    shape = lerp(shape, round(shape * bands) / bands, step(0.5, _Bands));

                    float2 edgeUV = abs(FogUV(p.xz) - 0.5) * 2.0;
                    float clear = smoothstep(_ClearRadius, _ClearRadius + _ClearFade, t) * (1.0 - smoothstep(0.7, 1.0, max(edgeUV.x, edgeUV.y)));
                    if (_PlayerClear > 0.0)
                        clear *= 1.0 - CrabCutoutAmount(p) * _PlayerClear;
                    shape *= clear;
                    if (shape <= 0.001)
                        continue;

                    float stepT = exp(-shape * extinction * dt);
                    float weight = transmittance * (1.0 - stepT);
                    scatter += weight * ShadeSample(p, h01, density, light, litColor);
                    weightedT += weight * t;
                    transmittance *= stepT;
                    if (transmittance < 0.01)
                        break;
                }

                // Unity's distance fog at the fog's average depth, as the shells' MixFog did.
                float opacity = 1.0 - transmittance;
                float meanT = weightedT / max(opacity, 1e-4);
                float fogFactor = ComputeFogFactor(TransformWorldToHClip(origin + rd * meanT).z);
                float3 fogged = MixFogColor(scatter, unity_FogColor.rgb * opacity, fogFactor);
                return float4(lerp(scatter, fogged, _SceneFog), transmittance);
            }
            ENDHLSL
        }

        // --------------------------------------------------------- composite
        Pass
        {
            Name "GroundFogVolumeComposite"
            Blend One SrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite

            half4 FragComposite(Varyings i) : SV_Target
            {
                return UpsampleFog(i.texcoord);
            }
            ENDHLSL
        }

        // -------------------------------------------------------- smoothing
        Pass
        {
            Name "GroundFogVolumeBlurH"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurH

            float4 FragBlurH(Varyings i) : SV_Target
            {
                return BlurFog(i.texcoord, float2(1.0, 0.0));
            }
            ENDHLSL
        }

        Pass
        {
            Name "GroundFogVolumeBlurV"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurV

            float4 FragBlurV(Varyings i) : SV_Target
            {
                return BlurFog(i.texcoord, float2(0.0, 1.0));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
