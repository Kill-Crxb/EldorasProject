// Anime metal, grown out of Crab/GemStylised. The gem paints every colour; metal paints what it reflects and
// lets the scene's light shade it, through the shared toon equation (CrabToonLighting.hlsl), so it sits in the
// world instead of glowing.
//
//   reflection  the reflected view ray in VIEW space: sky above a hard horizon, ground below, a bright line just
//               over the horizon. View space is the matcap trick: the bands stay readable from every camera
//               angle and sweep across the surface as the object turns.
//   stripes     a glint of light, two hard bands, nudged per copy by the seed. Across (default): one straight
//               line pair cut across the object on screen, placed in metres from its pivot. It sits where the
//               reflection meets the main light, so it runs along the blade as the sword or camera turns, and it
//               only shows when the surface is angled to reflect that light (Light Catch) and is lit. Straight on
//               any shape: a round pommel gets a line, not a ring. Reflection: the older look, bands of the
//               reflection vector, always on.
//   rim, glint  a stepped facing rim and a hard main-light highlight; both dim in shade (Highlights in Shade)
//   pattern     on the surface, in object space: Cells (Voronoi edges, the crystal grain of meteoric metal) or
//               Damascus (noise-warped layers). Etches the colour, cuts the reflection, can glow (HDR).
//
// Edge grind (14 Dec; Honed signed off 15 Dec and on by default): a band drawn in from the blade's outline on its flat faces, the honed
// cutting edge. It is measured in the blade's own space, so it stays on the blade however the sword moves. The
// shader can't see the outline, so BladeEdgeBake (Tools > Metal > Bake Blade Edge) writes it into the mesh: UV3 =
// (across, outline low side, outline high side, along) and UV4 = (across axis in object space, 1), all in units of
// the blade's widest half-width, so Edge Width 0.25 is a quarter of the way to the centre line at the widest point
// on any blade size or import scale. A mesh without the bake shows no band. The band can lighten or darken the
// metal (Edge Tint), tip its normal out toward the edge so it catches light as a separate facet (Bevel), boost the
// glint (Edge Glint), draw a grind line on its inner border, a bright micro edge at the very edge, and wave its
// border by the seed (Hamon, a katana temper line). The defaults are the Honed take (a lighter band, a third of the
// way in, hard border). Blade meshes get the bake on import (BladeEdgeImport), so every metal on every blade shows it;
// guards, pommels and anything else unbaked are untouched.
//
// Flat Anime (10 Dec, default 0.85): pulls the look back toward flat anime metal. The reflection mostly gives way
// to one flat colour, the horizon line fades out, the rim halves and the glint dot goes; the across glint stays.
//
// Opaque: writes depth, casts and receives shadows, and the depth passes feed the outline post (_ObjectID) and
// the occluder cutout, the same as FlatToonTriplanar.
//
// Per copy: GemLook gives the renderer its seed (unity_RendererUserValue, layout in CrabGemCommon.hlsl), which
// moves the pattern, nudges the stripes and jitters the tint. Per metal: one material each (MetalSetupTool).
//
// Unity 6 / URP 17.

Shader "Crab/MetalStylised"
{
    Properties
    {
        _BaseColor ("Metal Tint", Color) = (1, 1, 1, 1)
        _AnimeFlat ("Flat Anime (0 = shiny reflection, 1 = flat colour + glint)", Range(0, 1)) = 0.9
        _HueJitter ("Seed Hue Jitter (degrees)", Range(0, 30)) = 3
        _ValueJitter ("Seed Brightness Jitter", Range(0, 0.3)) = 0.05

        [Header(Reflection)][Space(4)]
        _SkyColor ("Sky (at horizon)", Color) = (0.62, 0.68, 0.76, 1)
        _SkyTopColor ("Sky (overhead)", Color) = (0.9, 0.94, 1, 1)
        _GroundColor ("Ground", Color) = (0.16, 0.17, 0.2, 1)
        _HorizonHeight ("Horizon Height", Range(-1, 1)) = 0
        _ViewFlatten ("Flat View (1 = horizon stays off flat faces)", Range(0, 1)) = 1
        _HorizonSoftness ("Horizon Softness", Range(0.001, 0.3)) = 0.02
        _GroundReach ("Ground Starts Below Horizon", Range(0, 1)) = 0.25
        [HDR] _HorizonColor ("Horizon Line", Color) = (1, 1, 1, 1)
        _HorizonLineWidth ("Horizon Line Width", Range(0, 0.3)) = 0.06

        [Header(Stripes)][Space(4)]
        [HDR] _StripeColor ("Stripe", Color) = (1, 1, 1, 1)
        _StripeAdd ("Stripe Strength", Range(0, 2)) = 0.54
        [Enum(Reflection, 0, Across, 1)] _StripeMode ("Stripe Space", Float) = 1
        _StripeTilt ("Stripe Tilt (degrees)", Range(-90, 90)) = 50
        _StripeScale ("Reflection: Stripe Scale", Range(0.25, 4)) = 1
        _StripeDensity ("Across: Band Scale (per metre)", Range(0.5, 20)) = 4.6
        _StripeSlide ("Across: Travel (metres)", Range(0, 2)) = 0
        _StripeCatch ("Across: Light Catch (reflection . light)", Range(-1, 1)) = 0
        _StripeCatchSoftness ("Across: Light Catch Softness", Range(0.001, 0.5)) = 0.5
        _StripeBands ("Bands (start, end, start, end)", Vector) = (0.22, 0.44, 0.51, 0.59)
        _StripeJitter ("Seed Stripe Shift", Range(0, 0.5)) = 0.1

        [Header(Edge Grind (needs a baked blade mesh))][Space(4)]
        [ToggleUI] _EdgeGrind ("Edge Grind", Float) = 1
        [Enum(Both, 0, One Side, 1, Other Side, 2)] _EdgeSides ("Edges", Float) = 0
        _EdgeWidth ("Width (of the widest half-width)", Range(0, 1)) = 0.3
        _EdgeSoftness ("Border Softness", Range(0, 0.1)) = 0
        [HDR] _EdgeTint ("Edge Tint (multiply, above 1 lightens)", Color) = (1.35, 1.37, 1.4, 1)
        _EdgeBevel ("Bevel (tips the band's normal to the edge)", Range(0, 2)) = 0
        _EdgeGlint ("Edge Glint (stripe boost on the band)", Range(0, 4)) = 1
        [HDR] _EdgeLineColor ("Grind Line / Micro Edge", Color) = (1.4, 1.45, 1.5, 1)
        _EdgeLineWidth ("Grind Line Width (0 = none)", Range(0, 0.2)) = 0
        _EdgeMicro ("Micro Edge Width (0 = none)", Range(0, 0.2)) = 0
        _EdgeWave ("Hamon Wave (0 = straight)", Range(0, 0.3)) = 0
        _EdgeWaveScale ("Hamon Waves (per half-width)", Range(0.05, 2)) = 0.6

        [Header(Rim and Glint)][Space(4)]
        _RimColor ("Rim", Color) = (0.85, 0.9, 1, 1)
        _RimThreshold ("Rim Position", Range(0, 1)) = 0.304
        _RimSoftness ("Rim Softness", Range(0.001, 0.2)) = 0.001
        [HDR] _GlintColor ("Glint", Color) = (2, 2, 2, 1)
        _GlintSize ("Glint Size", Range(0, 0.2)) = 0.02
        _GlintSoftness ("Glint Softness", Range(0.0001, 0.05)) = 0.0035
        _ShadeHighlight ("Highlights in Shade", Range(0, 1)) = 0

        [Header(Pattern)][Space(4)]
        [KeywordEnum(None, Cells, Damascus)] _Pattern ("Pattern", Float) = 0
        _PatternScale ("Pattern Scale (per metre)", Float) = 8
        _PatternWidth ("Pattern Line Width", Range(0.005, 0.5)) = 0.06
        _PatternAxis ("Damascus Layer Axis (object)", Vector) = (0, 1, 0, 0)
        _PatternWarp ("Damascus Warp", Range(0, 3)) = 1.2
        _PatternColor ("Pattern Etch (multiply)", Color) = (0.55, 0.57, 0.62, 1)
        _PatternReflect ("Pattern Cuts Reflection", Range(0, 1)) = 0.5
        [HDR] _PatternGlow ("Pattern Glow", Color) = (0, 0, 0, 1)

        [Header(Shading)][Space(4)]
        _ShadeColor ("Shade Tint (multiply)", Color) = (0.55, 0.56, 0.64, 1)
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

        [Header(Preview (renderer without GemLook))][Space(4)]
        _PreviewSeed ("Seed", Float) = 1

        // Read by the shared lighting equation; metal is never a face and has no halftone.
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
            half   _AnimeFlat;
            half   _HueJitter;
            half   _ValueJitter;
            half4  _SkyColor;
            half4  _SkyTopColor;
            half4  _GroundColor;
            half   _HorizonHeight;
            half   _ViewFlatten;
            half   _HorizonSoftness;
            half   _GroundReach;
            half4  _HorizonColor;
            half   _HorizonLineWidth;
            half4  _StripeColor;
            half   _StripeAdd;
            half   _StripeMode;
            half   _StripeTilt;
            half   _StripeScale;
            half   _StripeDensity;
            half   _StripeSlide;
            half   _StripeCatch;
            half   _StripeCatchSoftness;
            half4  _StripeBands;
            half   _StripeJitter;
            half4  _RimColor;
            half   _RimThreshold;
            half   _RimSoftness;
            half4  _GlintColor;
            half   _GlintSize;
            half   _GlintSoftness;
            half   _ShadeHighlight;
            half   _EdgeGrind;
            half   _EdgeSides;
            half   _EdgeWidth;
            half   _EdgeSoftness;
            half4  _EdgeTint;
            half   _EdgeBevel;
            half   _EdgeGlint;
            half4  _EdgeLineColor;
            half   _EdgeLineWidth;
            half   _EdgeMicro;
            half   _EdgeWave;
            half   _EdgeWaveScale;
            float  _PatternScale;
            half   _PatternWidth;
            float4 _PatternAxis;
            half   _PatternWarp;
            half4  _PatternColor;
            half   _PatternReflect;
            half4  _PatternGlow;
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
            float  _PreviewSeed;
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
            #pragma vertex MetalVertex
            #pragma fragment MetalFragment

            #pragma shader_feature_local_fragment _PATTERN_NONE _PATTERN_CELLS _PATTERN_DAMASCUS

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.crxb.crabsystem/Runtime/Rendering/Shaders/CrabToonLighting.hlsl"
            #include "../Gems/CrabGemCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 edgeA      : TEXCOORD3;  // BladeEdgeBake: across, outline low, outline high, along
                float4 edgeB      : TEXCOORD4;  // BladeEdgeBake: across axis (object space), 1 when baked
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogCoord   : TEXCOORD3;
                float4 edgeA      : TEXCOORD4;
                float4 edgeB      : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings MetalVertex(Attributes IN)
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
                OUT.edgeA = IN.edgeA;
                OUT.edgeB = IN.edgeB;
                return OUT;
            }

            float ValueNoise(float3 p, uint seed)
            {
                int3 i = (int3)floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(GemRand3(seed, i), GemRand3(seed, i + int3(1, 0, 0)), f.x);
                float b = lerp(GemRand3(seed, i + int3(0, 1, 0)), GemRand3(seed, i + int3(1, 1, 0)), f.x);
                float c = lerp(GemRand3(seed, i + int3(0, 0, 1)), GemRand3(seed, i + int3(1, 0, 1)), f.x);
                float d = lerp(GemRand3(seed, i + int3(0, 1, 1)), GemRand3(seed, i + int3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            // F2 − F1 of a 3D Voronoi: zero on the line between two cells, so a step on it draws the cell edges.
            float CellEdgeDistance(float3 p, uint seed)
            {
                int3 baseCell = (int3)floor(p);
                float3 local = frac(p);
                float f1 = 8.0;
                float f2 = 8.0;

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
                            f2 = dist < f1 ? f1 : min(f2, dist);
                            f1 = min(f1, dist);
                        }
                    }
                }
                return f2 - f1;
            }

            // 0 bare metal .. 1 fully on the pattern line or dark layer.
            half SurfacePattern(float3 positionOS, uint seed)
            {
                float3 p = positionOS * _PatternScale + SeededVector(seed, SLOT_PATTERN) * 10.0;

                #if defined(_PATTERN_CELLS)
                    return 1.0h - smoothstep(0.0h, _PatternWidth, CellEdgeDistance(p, seed));
                #elif defined(_PATTERN_DAMASCUS)
                    float warp = ValueNoise(p * 0.5, seed) + 0.5 * ValueNoise(p * 1.1, seed ^ 0x5151u);
                    float layer = dot(p, normalize(_PatternAxis.xyz + 1e-5)) + warp * _PatternWarp;
                    return smoothstep(-_PatternWidth, _PatternWidth, sin(layer * TWO_PI));
                #else
                    return 0.0h;
                #endif
            }

            struct EdgeGrindResult
            {
                half   band;     // 1 inside the honed band
                half   grindLine; // the grind line on the band's inner border
                half   micro;    // the bright micro edge at the very edge
                float3 outWS;    // from the centre line out to the nearer edge, world space
            };

            // The edge grind (see header). Distances are in blade half-widths, straight from the bake: the outline's
            // two sides at this point along the blade, minus where this pixel sits across it.
            EdgeGrindResult EdgeGrind(float4 edgeA, float4 edgeB, uint seed)
            {
                EdgeGrindResult result = (EdgeGrindResult)0;
                half baked = step(0.5h, dot(edgeB.xyz, edgeB.xyz)) * step(0.5h, _EdgeGrind);

                float toLow = edgeA.x - edgeA.y;
                float toHigh = edgeA.z - edgeA.x;
                toLow += step(1.5h, _EdgeSides) * 1e4;                                  // Other Side: low edge off
                toHigh += step(0.5h, _EdgeSides) * step(_EdgeSides, 1.5h) * 1e4;        // One Side: high edge off
                float side = toHigh < toLow ? 1.0 : -1.0;
                float toEdge = min(toLow, toHigh);

                // Hamon: the border wanders by the seed, each edge its own way, two octaves.
                float width = _EdgeWidth;
                UNITY_BRANCH
                if (_EdgeWave > 0.0h)
                {
                    float along = edgeA.w * _EdgeWaveScale + GemRand(seed, SLOT_EDGE) * 97.0;
                    float wave = ValueNoise(float3(along, side * 3.7, 0.5), seed ^ 0x6A6Au) * 0.7
                               + ValueNoise(float3(along * 2.7, side * 3.7, 4.5), seed ^ 0x3C3Cu) * 0.3;
                    width += (wave - 0.5) * 2.0 * _EdgeWave;
                }

                float aa = max(fwidth(toEdge), 1e-5);
                float soft = max(_EdgeSoftness, aa);
                result.band = (1.0h - smoothstep(width - soft, width + soft, toEdge)) * baked;
                result.grindLine = (1.0h - smoothstep(_EdgeLineWidth * 0.5 - aa, _EdgeLineWidth * 0.5 + aa, abs(toEdge - width)))
                            * step(1e-4h, _EdgeLineWidth) * baked;
                result.micro = (1.0h - smoothstep(_EdgeMicro - aa, _EdgeMicro + aa, toEdge)) * step(1e-4h, _EdgeMicro) * baked;
                // Not normalised by the helper: an unbaked mesh has a zero axis, and normalising zero is NaN.
                float3 outWS = TransformObjectToWorldDir(edgeB.xyz * side, false);
                result.outWS = outWS * rsqrt(max(dot(outWS, outWS), 1e-8));
                return result;
            }

            // The reflected view ray against a painted sky and ground, in view space (see header).
            half3 ReflectedEnvironment(float3 reflectionVS)
            {
                half up = reflectionVS.y - _HorizonHeight;
                half3 sky = lerp(_SkyColor.rgb, _SkyTopColor.rgb, smoothstep(0.0h, 1.0h, up));
                // Ground starts Ground Reach below the horizon, so faces tipped only slightly down (the narrowing
                // just above a guard) stay sky while the line stays put. Between line and ground: sky at horizon.
                half above = smoothstep(-_HorizonSoftness, _HorizonSoftness, up + _GroundReach);
                half3 environment = lerp(_GroundColor.rgb, sky, above);

                half overLine = smoothstep(-_HorizonSoftness, _HorizonSoftness, up);
                half horizonLine = overLine * (1.0h - smoothstep(_HorizonLineWidth - _HorizonSoftness, _HorizonLineWidth + _HorizonSoftness, up));
                // Flat Anime fades the horizon line out first: it was the busiest part of the look.
                half lineAmount = step(1e-4h, _HorizonLineWidth) * saturate(1.0h - _AnimeFlat * 2.0h);
                return lerp(environment, _HorizonColor.rgb, horizonLine * lineAmount);
            }

            // The glint (see header). Tilt turns the measuring direction in the view plane; the bands run at right
            // angles to it, so 35 gives steep diagonal cuts across both upright and lying blades.
            half Stripes(float3 reflectionVS, float3 positionWS, float3 lightVS, half shift)
            {
                half angle = radians(_StripeTilt);
                half2 direction = half2(cos(angle), sin(angle));
                half t;

                UNITY_BRANCH
                if (_StripeMode > 0.5h)
                {
                    // Metres along the cut direction from the pivot, minus where the light reflects: the line sits
                    // on the spot that mirrors the light and travels as that spot moves. No repeat: one glint.
                    float3 pivotWS = GetObjectToWorldMatrix()._m03_m13_m23;
                    float along = dot(TransformWorldToViewDir(positionWS - pivotWS, false).xy, direction);
                    float target = dot((reflectionVS - lightVS).xy, direction) * _StripeSlide;
                    t = (along + target) * _StripeDensity + 0.5 + shift;
                }
                else
                {
                    t = dot(reflectionVS.xy, direction) * 0.5h * _StripeScale + 0.5h + shift;
                }

                half bandA = step(_StripeBands.x, t) * step(t, _StripeBands.y);
                half bandB = step(_StripeBands.z, t) * step(t, _StripeBands.w);
                return max(bandA, bandB);
            }

            half4 MetalFragment(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                GemValue metal = ReadGemValue(_PreviewSeed, 0, 0);
                float3 normalWS = normalize(IN.normalWS);

                EdgeGrindResult edge = EdgeGrind(IN.edgeA, IN.edgeB, metal.seed);
                // Bevel: the band leans out toward the edge, so it reflects and shades as its own facet.
                normalWS = normalize(normalWS + edge.outWS * (_EdgeBevel * edge.band));

                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                // Reflect the camera's forward instead of the per-pixel view ray (Flat View): with perspective the ray
                // tilts down the screen, so a long upright blade swept through the horizon and split light / dark
                // halfway. Flat, each face keeps one reflection and the horizon falls on the bevels.
                float3 reflectViewWS = normalize(lerp(viewWS, UNITY_MATRIX_V[2].xyz, _ViewFlatten));
                float3 reflectionVS = TransformWorldToViewDir(reflect(-reflectViewWS, normalWS), true);

                half pattern = SurfacePattern(IN.positionOS, metal.seed);
                half reflectKeep = 1.0h - pattern * _PatternReflect;

                half3 tint = JitterColour(_BaseColor.rgb, metal.seed, _HueJitter, 0.0h, _ValueJitter);
                // Flat Anime: the metal is mostly one flat colour (the sky-at-horizon tone), shaded by the toon
                // light; a little of the sky / ground split stays (20% at full) so the bevels still read.
                half3 environment = lerp(ReflectedEnvironment(reflectionVS), _SkyColor.rgb, _AnimeFlat * 0.8h);
                half3 albedo = environment * tint;
                albedo *= lerp(half3(1, 1, 1), _PatternColor.rgb, pattern);
                albedo *= lerp(half3(1, 1, 1), _EdgeTint.rgb, edge.band);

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

                half lit = saturate(max(max(directRamp.r, directRamp.g), directRamp.b));
                half highlight = lerp(_ShadeHighlight, 1.0h, lit) * reflectKeep;

                half shift = (GemRand(metal.seed, SLOT_STRIPE) - 0.5h) * 2.0h * _StripeJitter;
                float3 lightVS = TransformWorldToViewDir(mainLight.direction, true);
                half stripe = Stripes(reflectionVS, IN.positionWS, lightVS, shift);

                // Across is a glint: it needs the surface angled to mirror the main light, and that light landing.
                UNITY_BRANCH
                if (_StripeMode > 0.5h)
                {
                    half mirror = dot(reflect(-viewWS, normalWS), mainLight.direction);
                    half catchLight = smoothstep(_StripeCatch - _StripeCatchSoftness, _StripeCatch + _StripeCatchSoftness, mirror);
                    half landed = saturate(max(max(mainRamp.r, mainRamp.g), mainRamp.b));
                    stripe *= catchLight * landed * reflectKeep;
                }
                else
                {
                    stripe *= highlight;
                }
                stripe *= lerp(1.0h, _EdgeGlint, edge.band);
                colour += stripe * _StripeColor.rgb * _StripeAdd;

                half facing = 1.0h - saturate(dot(normalWS, viewWS));
                half rim = smoothstep(_RimThreshold - _RimSoftness, _RimThreshold + _RimSoftness, facing);
                colour = lerp(colour, _RimColor.rgb * tint, rim * highlight * (1.0h - 0.5h * _AnimeFlat));

                // Main light only, and only where it lands: a glint never shows in shade.
                half mainLit = saturate(max(max(mainRamp.r, mainRamp.g), mainRamp.b));
                half halfDot = dot(normalWS, normalize(mainLight.direction + viewWS));
                half glintEdge = 1.0h - _GlintSize;
                half glint = smoothstep(glintEdge - _GlintSoftness, glintEdge + _GlintSoftness, halfDot) * step(1e-4h, _GlintSize);
                colour += glint * mainLit * reflectKeep * _GlintColor.rgb * (1.0h - _AnimeFlat);

                // Grind line and micro edge: drawn over the metal, dimmer in shade so they stay part of the blade.
                half edgeLines = saturate(edge.grindLine + edge.micro);
                colour = lerp(colour, _EdgeLineColor.rgb * tint * lerp(0.55h, 1.0h, lit), edgeLines);

                colour += pattern * _PatternGlow.rgb;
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
