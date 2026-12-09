// Volume fog, and sky clouds with Sky Layer on. Assign the material to VolumeFogFeature on the
// renderer; VolumeFogField in the scene supplies the terrain heightmap and the 3D noise. Pass 0
// marches each pixel's view ray through a 3D density field at reduced resolution; passes 2-3
// smooth it (optional); pass 1 upsamples by depth and blends it over the scene
// (fog colour + scene x transmittance).
//
// The density keeps the ground fog's rule - a threshold that rises with height above the
// ground - in 3D, so thin fog hugs the terrain and the dense patches billow up into cloud
// shapes. Because nothing is a sheet, there are no layer lines from any angle, and the camera
// can sit inside it.
//
// Anime look: the march only finds how much fog there is, how lit it is (shadow map, one self
// shadow tap toward the sun, height light, through one threshold) and how far away it sits.
// The full-resolution composite then paints it flat: opacity in bands, lit / shade in tone
// steps, distance in steps toward a far colour, and a line along the silhouette - so every edge
// is crisp at screen resolution, whatever the march resolution.

Shader "Crab/VolumeFog"
{
    Properties
    {
        [Header(Volume)]
        _Height ("Height Above Ground (m)", Float) = 14
        _BaseOffset ("Base Offset (m)", Float) = -1
        [Toggle] _SkyLayer ("Sky Layer (flat, Base Offset above the highest terrain point)", Float) = 0
        _MaxDistance ("Max Distance (m)", Float) = 180
        [IntRange] _Steps ("Steps", Range(8, 192)) = 72
        _StepCurve ("Step Curve (above 1 packs steps near the camera)", Range(1, 3)) = 1.8
        _Jitter ("Step Jitter (grain vs banding)", Range(0, 1)) = 1
        _BlurRadius ("Smoothing (march texels, 0 off)", Range(0, 4)) = 1.5
        _DepthAware ("Depth Awareness (low ignores grass, high keeps silhouettes)", Range(1, 50)) = 15
        _ClearRadius ("Camera Clear Radius (m)", Float) = 1
        _ClearFade ("Camera Clear Fade (m)", Float) = 4
        _PlayerClear ("Player Clear (needs OccluderCutout)", Range(0, 1)) = 0.8

        [Header(Shape)]
        _ShapeScale ("Shape Scale (tiles per m)", Float) = 0.012
        _VerticalSquash ("Vertical Squash", Range(1, 8)) = 3
        _Puffiness ("Puffiness (0 streaky drifts, 1 round puffs)", Range(0, 1)) = 0.55
        _DetailScale ("Detail Scale (tiles per m)", Float) = 0.07
        _Warp ("Warp", Range(0, 1)) = 0.2
        _Erosion ("Detail Erosion", Range(0, 1)) = 0.5
        _Wind ("Wind (xy drift m per s, z morph - detail churn m per s)", Vector) = (1.5, 0.5, 0.4, 0)
        _Coverage ("Coverage Threshold", Range(0, 1)) = 0.45
        _Billow ("Billow (threshold rise to top)", Range(0, 1)) = 0.3
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.12
        _Haze ("Ground Haze", Range(0, 1)) = 0.12
        _HazeHeight ("Ground Haze Height (0-1 of Height)", Range(0.01, 1)) = 0.2
        _Density ("Density (per m)", Float) = 0.3
        _HeightFalloff ("Height Falloff (soft top, 0 off)", Range(0, 8)) = 0

        [Header(Shading)]
        _LitColor ("Lit Color", Color) = (0.9, 0.88, 0.84, 1)
        _ShadeColor ("Shade Color", Color) = (0.4, 0.42, 0.48, 1)
        _LightTint ("Light Colour Influence", Range(0, 1)) = 0.5
        _BottomShade ("Bottom Light", Range(0, 1)) = 0.45
        _SelfShadow ("Self Shadow Strength", Float) = 1.5
        _SelfShadowReach ("Self Shadow Reach (m)", Float) = 2
        _LitThreshold ("Lit Threshold", Range(0, 1)) = 0.45
        _LitSoftness ("Lit Softness", Range(0.001, 0.5)) = 0.08
        _SunGlow ("Sun Glow", Range(0, 4)) = 1
        _SunGlowPower ("Sun Glow Tightness", Range(1, 64)) = 8
        _Bands ("Posterise Bands (0 off)", Range(0, 8)) = 4
        _SceneFog ("Scene Fog Blend", Range(0, 1)) = 1
        _SceneFogColour ("Take Scene Fog Colour", Range(0, 1)) = 0

        [Header(Form)]
        _SurfaceShading ("Surface Shading (form from the fog's own shape)", Range(0, 1)) = 0.8
        _SurfaceAt ("Surface At (density that counts as the outside)", Range(0.05, 1)) = 0.3
        _NormalStep ("Normal Sample Step (m)", Float) = 2
        _SurfaceWrap ("Surface Light Wrap", Range(0, 1)) = 0.4

        [Header(Anime)]
        _ToneSteps ("Tone Steps (1 = two tones, 0 smooth)", Range(0, 4)) = 1
        _SolidAt ("Solid At (opacity that reads fully solid)", Range(0.05, 1)) = 1
        _EdgeColor ("Edge Line Color (alpha = strength)", Color) = (1, 1, 1, 0.6)
        _EdgeWidth ("Edge Line Width (px)", Range(0.5, 6)) = 2
        [Toggle] _EdgeOuterOnly ("Edge Line on Outer Silhouette Only", Float) = 1
        _EdgeDepth ("Edge Line at Depth Jumps (fraction, 0 off)", Range(0, 1)) = 0.15
        [Toggle] _EdgeTone ("Edge Line at Tone Changes", Float) = 0
        _FarColor ("Far Color (alpha = strength)", Color) = (0.75, 0.84, 0.95, 0.5)
        _FarStart ("Far Start (m)", Float) = 20
        _FarEnd ("Far End (m)", Float) = 150
        _FarSteps ("Far Steps (0 smooth)", Range(0, 6)) = 3

        [Header(Debug)]
        [Enum(Off, 0, Fog Distance, 1, Lit Amount, 2, Bands, 3)] _DebugView ("Debug View", Float) = 0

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

        float _Height;
        float _BaseOffset;
        float _MaxDistance;
        float _Steps;
        float _StepCurve;
        float _ClearRadius;
        float _ClearFade;
        float _PlayerClear;
        float _ShapeScale;
        float _VerticalSquash;
        float _Puffiness;
        float _DetailScale;
        float _Warp;
        float _Erosion;
        float4 _Wind;
        float _Coverage;
        float _Billow;
        float _EdgeSoftness;
        float _Haze;
        float _HazeHeight;
        float _Density;
        half4 _LitColor;
        half4 _ShadeColor;
        float _LightTint;
        float _BottomShade;
        float _SelfShadow;
        float _SelfShadowReach;
        float _LitThreshold;
        float _LitSoftness;
        float _SunGlow;
        float _SunGlowPower;
        float _Bands;
        float _SceneFog;
        float _StirCarve;
        float _StirPush;
        float _StirSwirl;
        float _SkyLayer;
        float _Jitter;
        float _HeightFalloff;
        float _SceneFogColour;
        float _ToneSteps;
        float _SurfaceShading;
        float _SurfaceAt;
        float _NormalStep;
        float _SurfaceWrap;
        float _SolidAt;
        half4 _EdgeColor;
        float _EdgeWidth;
        float _EdgeOuterOnly;
        float _EdgeDepth;
        float _EdgeTone;
        half4 _FarColor;
        float _FarStart;
        float _FarEnd;
        float _FarSteps;
        float _DebugView;

        // Lit amount for a march texel: the volume's own (r) blended toward the surface
        // shading (b) by Surface Shading, then stepped into tones. Both are premultiplied.
        float StepValue(float value, float steps)
        {
            return steps >= 0.5 ? round(value * steps) / steps : value;
        }

        float FogLit(float4 march, float opacity)
        {
            float volumeLit = saturate(march.r / opacity);
            float surfaceLit = saturate(march.b / opacity);
            return StepValue(lerp(volumeLit, surfaceLit, _SurfaceShading), _ToneSteps);
        }

        ENDHLSL

        // ------------------------------------------------------------- march
        Pass
        {
            Name "VolumeFogMarch"

            HLSLPROGRAM
            #pragma vertex FullscreenVert
            #pragma fragment FragMarch
            #pragma target 4.5

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.crxb.crabsystem/Runtime/Rendering/Shaders/CrabOccluderCutout.hlsl"
            #include "Assets/_Staging/Displacement/CrabDisplacement.hlsl"
            #include "Assets/_Staging/GroundFog/FogTerrain.hlsl"

            // Published by VolumeFogField.
            TEXTURE2D(_VFogHeightTex);  SAMPLER(sampler_VFogHeightTex);
            TEXTURE3D(_VFogNoiseTex);   SAMPLER(sampler_VFogNoiseTex);
            float4 _VFogTerrainOrigin;  // xyz terrain origin
            float4 _VFogTerrainSize;    // xyz terrain size, w heightmap resolution

            // Sky Layer: a flat band above the highest terrain point (clouds); otherwise it follows
            // the terrain.
            float FogHeight01(float3 p)
            {
                float ground = _VFogTerrainOrigin.y + _VFogTerrainSize.y + _BaseOffset;
                if (_SkyLayer < 0.5)
                    ground = FogTerrainHeight(TEXTURE2D_ARGS(_VFogHeightTex, sampler_VFogHeightTex), p.xz, _VFogTerrainOrigin.xyz, _VFogTerrainSize) + _BaseOffset;
                return (p.y - ground) / _Height;
            }

            // The cloud body from a noise sample: Perlin and Worley blended by Puffiness, then a
            // threshold that rises with height.
            float FogBody(float4 noise, float h01)
            {
                float shape = lerp(noise.r, noise.b, _Puffiness);
                return saturate((shape - _Coverage - h01 * _Billow) / _EdgeSoftness);
            }

            // Shape only (one noise read, no warp, detail or stir) for the self-shadow tap,
            // which only needs to know roughly how much fog sits toward the sun.
            float FogShadowDensity(float3 p)
            {
                float h01 = FogHeight01(p);
                if (h01 < 0.0 || h01 > 1.0)
                    return 0.0;

                float3 q = float3(p.x, h01 * _Height, p.z) - float3(_Wind.x, 0.0, _Wind.y) * _Time.y;
                float4 noise = SAMPLE_TEXTURE3D_LOD(_VFogNoiseTex, sampler_VFogNoiseTex, q * _ShapeScale * float3(1.0, _VerticalSquash, 1.0), 0);
                return FogBody(noise, h01);
            }

            // The noise is laid out by height above the ground, not world height, so the fog's
            // shapes ride over hills instead of being sliced by them.
            float FogDensity(float3 p, float h01)
            {
                if (h01 < 0.0 || h01 > 1.0)
                    return 0.0;

                float stir;
                float2 xz = FogStirRead(p.xz, _StirPush, _StirSwirl, stir);
                float time = _Time.y;
                float3 q = float3(xz.x, h01 * _Height, xz.y) - float3(_Wind.x, 0.0, _Wind.y) * time;

                float3 detailUVW = (q - float3(0.0, _Wind.z * time, 0.0)) * _DetailScale;
                float detail = SAMPLE_TEXTURE3D_LOD(_VFogNoiseTex, sampler_VFogNoiseTex, detailUVW, 0).g;

                float3 shapeUVW = q * _ShapeScale * float3(1.0, _VerticalSquash, 1.0) + (detail - 0.5) * _Warp;
                float4 noise = SAMPLE_TEXTURE3D_LOD(_VFogNoiseTex, sampler_VFogNoiseTex, shapeUVW, 0);

                float body = FogBody(noise, h01);
                body = saturate(body - (1.0 - body) * detail * _Erosion);

                // Height Falloff thins the fog exponentially with height, so it has a soft top
                // instead of a wall.
                float haze = _Haze * saturate(1.0 - h01 / _HazeHeight);
                float top = (1.0 - smoothstep(0.75, 1.0, h01)) * exp(-h01 * _HeightFalloff);
                return saturate(max(body, haze) * top - stir * _StirCarve);
            }

            // Toon: every light term goes through one threshold. 0 shade, 1 lit.
            float LitAmount(float3 p, float h01, float3 lightDir)
            {
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));

                float towardSun = FogShadowDensity(p + lightDir * _SelfShadowReach);
                float selfShadow = exp(-towardSun * _SelfShadowReach * 2.0 * _Density * _SelfShadow);

                float lit = shadow * selfShadow * lerp(_BottomShade, 1.0, h01);
                return smoothstep(_LitThreshold - _LitSoftness, _LitThreshold + _LitSoftness, lit);
            }

            // Where the ray is inside the fog's height band, from the lowest terrain point to the
            // highest plus the fog height.
            float2 SlabSpan(float originY, float dirY)
            {
                float sky = step(0.5, _SkyLayer);
                float yMin = _VFogTerrainOrigin.y + _VFogTerrainSize.y * sky + _BaseOffset;
                float yMax = _VFogTerrainOrigin.y + _VFogTerrainSize.y + _BaseOffset + _Height;
                return RaySlab(originY, dirY, yMin, yMax);
            }

            // Form: where the ray first meets fog denser than Surface At, treat the fog as a
            // surface. Its normal comes from the gradient of the base shape there (four
            // shape-only reads, once per pixel) - not the detailed density, whose erosion and warp
            // broke the shading into small blotches - and N.L through the toon threshold shades it
            // like any other object: lit tops, shaded sides and undersides, which is what makes a
            // cel-shaded mass read as a volume rather than a flat shape.
            float SurfaceLit(float3 p, float3 lightDir)
            {
                float3 dx = p + float3(_NormalStep, 0.0, 0.0);
                float3 dy = p + float3(0.0, _NormalStep, 0.0);
                float3 dz = p + float3(0.0, 0.0, _NormalStep);
                float3 gradient = float3(FogShadowDensity(dx), FogShadowDensity(dy), FogShadowDensity(dz)) - FogShadowDensity(p);
                float3 normal = normalize(-gradient + float3(0.0, 1e-4, 0.0));

                float wrapped = (dot(normal, lightDir) + _SurfaceWrap) / (1.0 + _SurfaceWrap);
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                return smoothstep(_LitThreshold - _LitSoftness, _LitThreshold + _LitSoftness, saturate(wrapped) * shadow);
            }

            // Out: r lit amount x opacity, g distance x opacity, b surface lit x opacity,
            // a transmittance. Premultiplied, so
            // smoothing and upsampling average them fairly against empty texels.
            float4 FragMarch(FullscreenVaryings i) : SV_Target
            {
                float3 origin = _WorldSpaceCameraPos;
                float3 rd;
                float sceneDist;
                SceneRay(i.uv, rd, sceneDist);

                float2 span = SlabSpan(origin.y, rd.y);
                float tStart = max(span.x, 0.0);
                float tEnd = min(min(span.y, sceneDist), _MaxDistance);
                if (tEnd <= tStart)
                    return float4(0.0, 0.0, 0.0, 1.0);

                float3 lightDir = GetMainLight().direction;

                // Per-pixel jitter of where the steps fall turns banding between steps into grain.
                float jitter = lerp(0.5, InterleavedGradientNoise(i.positionCS.xy, 0), _Jitter);
                float spanLength = tEnd - tStart;
                float transmittance = 1.0;
                float litSum = 0.0;
                float distanceSum = 0.0;
                float surfaceLit = -1.0;

                [loop]
                for (int s = 0; s < (int)_Steps; s++)
                {
                    float a = pow(saturate((s + jitter) / _Steps), _StepCurve);
                    float b = pow(saturate((s + 1.0 + jitter) / _Steps), _StepCurve);
                    float t = tStart + a * spanLength;
                    float dt = (b - a) * spanLength;
                    float3 p = origin + rd * t;

                    float h01 = FogHeight01(p);
                    float clear = smoothstep(_ClearRadius, _ClearRadius + _ClearFade, t);
                    if (_PlayerClear > 0.0)
                        clear *= 1.0 - CrabCutoutAmount(p) * _PlayerClear;
                    float density = FogDensity(p, h01) * clear;
                    if (density <= 0.001)
                        continue;

                    if (surfaceLit < 0.0 && density > _SurfaceAt)
                        surfaceLit = SurfaceLit(p, lightDir);

                    float stepT = exp(-density * _Density * dt);
                    float weight = transmittance * (1.0 - stepT);
                    litSum += weight * LitAmount(p, h01, lightDir);
                    distanceSum += weight * t;
                    transmittance *= stepT;
                    if (transmittance < 0.01)
                        break;
                }

                // Thin fog that never reaches Surface At keeps the volume's own lighting.
                float opacity = 1.0 - transmittance;
                float surface = surfaceLit < 0.0 ? litSum / max(opacity, 1e-4) : surfaceLit;
                return float4(litSum, distanceSum, surface * opacity, transmittance);
            }
            ENDHLSL
        }

        // --------------------------------------------------------- composite
        Pass
        {
            Name "VolumeFogComposite"
            Blend One SrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite
            #pragma multi_compile_fog

            // Painted fog reads as solid masses, not tinted glass: anything past Solid At counts
            // as fully opaque, and the thinner fog stretches to fill the bands below it.
            float SolidOpacity(float opacity)
            {
                return saturate(opacity / _SolidAt);
            }

            // Which opacity band a pixel falls in; with bands off, just fog or no fog.
            float FogBand(float opacity)
            {
                return _Bands >= 0.5 ? round(opacity * max(_Bands, 1.0)) : step(0.05, opacity);
            }

            // Lines where the fog's shape changes, drawn on this pixel's side:
            // - silhouette: a neighbour Edge Width away is empty (or, with Outer Only off, in a
            //   lower band);
            // - depth jump: a neighbour's fog sits more than Edge At Depth Jumps further away, so
            //   this pixel is the front of a bank overlapping one behind it (peaks against the
            //   fog beyond);
            // - tone change (optional): a neighbour is in a lighter tone step, so the shaded side
            //   of a bank gets a line where it turns into the light.
            // A neighbour on something nearer (a hill or tree in front) doesn't count: there the
            // fog stops because it is hidden, not because its shape ends.
            void EdgeTap(float2 uv, out float band, out float depth, out float tone)
            {
                float4 tap = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                float opacity = max(1.0 - tap.a, 1e-4);
                band = FogBand(SolidOpacity(1.0 - tap.a));
                depth = tap.g / opacity;
                tone = FogLit(tap, opacity);
            }

            // The centre is read the same plain bilinear way as its neighbours, so the
            // comparison isn't thrown off by the upsample's per-pixel depth weighting (which
            // flickers between grass blades and the ground behind them).
            float EdgeLine(float2 uv)
            {
                float centreBand;
                float centreDistance;
                float centreTone;
                EdgeTap(uv, centreBand, centreDistance, centreTone);
                if (centreBand <= 0.0)
                    return 0.0;

                float2 pixel = _EdgeWidth / _ScaledScreenParams.xy;
                float centreEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float limit = _EdgeOuterOnly > 0.5 ? 0.0 : centreBand - 1.0;
                float edge = 0.0;

                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float2 tapUV = uv + float2(cos(k * HALF_PI), sin(k * HALF_PI)) * pixel;
                    float tapEye = LinearEyeDepth(SampleSceneDepth(tapUV), _ZBufferParams);
                    if (tapEye < centreEye * 0.75)
                        continue;

                    float tapBand;
                    float tapDistance;
                    float tapTone;
                    EdgeTap(tapUV, tapBand, tapDistance, tapTone);

                    float silhouette = step(tapBand, limit);
                    float depthJump = step(0.5, tapBand) * step(1e-3, _EdgeDepth) * step(centreDistance * (1.0 + _EdgeDepth), tapDistance);
                    float toneChange = step(0.5, tapBand) * step(0.5, _EdgeTone) * step(centreTone + 0.01, tapTone);
                    edge = max(edge, max(silhouette, max(depthJump, toneChange)));
                }
                return edge;
            }

            // Scene Fog Colour pulls both tones toward Unity's fog colour, keeping their
            // light-to-shade ratio, so the fog sits in the same air as the distance fog and sky.
            void FogTones(out half3 lit, out half3 shade)
            {
                half3 shadeTarget = unity_FogColor.rgb * (Luminance(_ShadeColor.rgb) / max(Luminance(_LitColor.rgb), 1e-3));
                shade = lerp(_ShadeColor.rgb, shadeTarget, _SceneFogColour);
                lit = lerp(_LitColor.rgb, unity_FogColor.rgb, _SceneFogColour) * lerp(half3(1.0, 1.0, 1.0), _MainLightColor.rgb, _LightTint);
            }

            half4 FragComposite(Varyings i) : SV_Target
            {
                float4 fog = UpsampleFog(i.texcoord);
                float opacity = 1.0 - fog.a;
                if (opacity < 1e-3)
                    return half4(0.0, 0.0, 0.0, 1.0);

                float lit = FogLit(fog, opacity);
                float fogDistance = fog.g / opacity;

                half3 litColor;
                half3 shadeColor;
                FogTones(litColor, shadeColor);

                float3 farWS = ComputeWorldSpacePosition(i.texcoord, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 rd = normalize(farWS - _WorldSpaceCameraPos);
                float glow = _SunGlow * pow(saturate(dot(rd, _MainLightPosition.xyz)), _SunGlowPower);
                half3 color = lerp(shadeColor, litColor * (1.0 + glow), lit);

                // Painted depth: flat steps toward the far colour, like background layers.
                float far = StepValue(saturate((fogDistance - _FarStart) / max(_FarEnd - _FarStart, 1e-3)), _FarSteps);
                color = lerp(color, _FarColor.rgb, far * _FarColor.a);

                // Unity's distance fog at the fog's own depth, so far fog melts into the scene
                // fog like everything else does.
                float fogFactor = ComputeFogFactor(TransformWorldToHClip(_WorldSpaceCameraPos + rd * fogDistance).z);
                color = lerp(color, MixFog(color, fogFactor), _SceneFog);

                float solid = SolidOpacity(opacity);
                float band = FogBand(solid);
                float stepped = _Bands >= 0.5 ? band / max(_Bands, 1.0) : solid;
                float edge = EdgeLine(i.texcoord) * _EdgeColor.a;

                // Debug views, opaque wherever there is fog: distance as repeating 10 m stripes
                // (edges show where a bank sits in front of fog further back), the stepped lit
                // amount, or the bands. Lines still draw on top.
                float3 debugColor = _DebugView < 1.5 ? frac(fogDistance / 10.0).xxx : (_DebugView < 2.5 ? lit.xxx : (band / max(_Bands, 1.0)).xxx);
                if (_DebugView > 0.5)
                    return half4(lerp(debugColor, _EdgeColor.rgb, edge), 0.0);
                float3 rgb = lerp(color * stepped, _EdgeColor.rgb, edge);
                return half4(rgb, (1.0 - stepped) * (1.0 - edge));
            }
            ENDHLSL
        }

        // -------------------------------------------------------- smoothing
        Pass
        {
            Name "VolumeFogBlurH"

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
            Name "VolumeFogBlurV"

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
