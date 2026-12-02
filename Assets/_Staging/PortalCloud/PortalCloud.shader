// Sky portal shells. One parametric mesh (x = around 0..1, y = apex 0 .. mouth 1)
// is shaped here into a bell and drawn _LayerCount times; SV_InstanceID is the
// layer, innermost first so the far shells draw before the near ones when seen
// from below. Each shell is smaller and sits deeper into the bell, so looking up
// into the mouth the shells slide against each other: that is the parallax.
// Cloud shapes are the ground fog's noise sampled on a circle per radius, so the
// swirl has no seam where the angle wraps. Unlit and emissive on purpose: a
// portal should glow, not take the sun's shading.
// Placement, phase, swirl time and seed come from PortalCloudRenderer through a
// property block; look tuning lives here.

Shader "Crab/PortalCloud"
{
    Properties
    {
        [Header(Shape)]
        _MouthRadius ("Mouth Radius (m)", Float) = 14
        _Height ("Height (m)", Float) = 9
        _Flare ("Flare (below 1 dome, above 1 funnel)", Range(0.2, 3)) = 0.6
        _MouthDroop ("Mouth Droop (m)", Float) = 1.5
        _Wobble ("Rim Wobble", Range(0, 0.5)) = 0.12
        _WobbleScale ("Wobble Scale", Float) = 2.5
        _WobbleSpeed ("Wobble Speed", Float) = 0.25

        [Header(Shells)]
        [IntRange] _LayerCount ("Layer Count", Range(4, 48)) = 18
        _InnerScale ("Innermost Shell Scale", Range(0.05, 1)) = 0.35
        _Depth ("Innermost Shell Depth (m)", Float) = 6
        _Dither ("Layer Dither", Range(0, 2)) = 1

        [Header(Swirl)]
        _SwirlSpeed ("Swirl Speed (turns per s)", Float) = 0.04
        _LayerSpeedUp ("Inner Layers Faster", Range(0, 4)) = 1.5
        _CounterRotate ("Counter-rotate Alternate Layers", Range(0, 1)) = 0
        _CoreSpinUp ("Core Spin-up (winds toward the apex)", Range(0, 4)) = 1
        _SpinUpCycle ("Spin-up Cycle (s)", Range(1, 30)) = 8
        _Twist ("Twist (turns apex to mouth)", Float) = 0.6
        [IntRange] _Arms ("Spiral Arms", Range(0, 8)) = 3
        _ArmStrength ("Arm Strength", Range(0, 1)) = 0.35

        [Header(Density)]
        _NoiseScale ("Noise Scale Around", Float) = 2.5
        _RadialScale ("Noise Scale Apex to Mouth", Float) = 4
        _Warp ("Warp", Range(0, 4)) = 1.2
        _Inflow ("Inflow (toward apex, per s)", Float) = 0.12
        _Morph ("Morph Speed", Float) = 0.08
        _Coverage ("Coverage Threshold", Range(0, 1)) = 0.42
        _LayerThin ("Inner Layer Thinning", Range(-1, 1)) = 0.1
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.1
        _Bands ("Posterise Bands (0 off)", Range(0, 8)) = 0
        _Opacity ("Opacity", Range(0, 1)) = 0.9

        [Header(Colour)]
        [HDR] _RimColor ("Rim Colour", Color) = (0.18, 0.06, 0.35, 1)
        [HDR] _MidColor ("Mid Colour", Color) = (0.55, 0.20, 0.85, 1)
        [HDR] _CoreColor ("Core Colour", Color) = (1.6, 2.2, 3.0, 1)
        _ColorByLayer ("Colour by Layer (0 by radius)", Range(0, 1)) = 0.7
        _ColorBands ("Colour Bands (0 off)", Range(0, 8)) = 0
        [Toggle(_PORTAL_RAMP)] _UseRamp ("Use Ramp Instead", Float) = 0
        [NoScaleOffset] _RampTex ("Ramp (rim left, core right)", 2D) = "white" {}
        _RampIntensity ("Ramp Intensity", Float) = 1
        [HDR] _EdgeColor ("Cloud Edge Glow", Color) = (0.9, 0.6, 1.4, 1)
        _EdgeWidth ("Edge Glow Width", Range(0.01, 1)) = 0.25
        _ApexGlow ("Apex Glow", Range(0, 4)) = 1
        _PulseSpeed ("Pulse Speed (rings per s)", Float) = 0.3
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.2
        _FogAmount ("Scene Fog Influence", Range(0, 1)) = 0.4

        [Header(Phase  driven by PortalCloudRenderer)]
        _PhaseOrder ("Order (0 rim first, 1 core first)", Range(0, 1)) = 0
        _PhaseStagger ("Stagger (0 together, 1 one by one)", Range(0, 1)) = 0.6
        _PhaseGrow ("Start Scale", Range(0, 1)) = 0.3
        _PhaseDrop ("Descend From (m)", Float) = 6
        _PhaseWash ("Wash In (threshold at start)", Range(0, 1)) = 0.6

        [Header(Fades)]
        _MouthFade ("Mouth Fade", Range(0.001, 0.5)) = 0.15
        _ApexFade ("Apex Fade", Range(0.001, 0.5)) = 0.06
        _GrazingFade ("Edge-on Fade", Range(0, 1)) = 0.6
        _SoftDistance ("Soft Contact (m)", Float) = 2
        _NearFade ("Camera Near Fade (m)", Float) = 3

        [Header(Blend)]
        [Enum(Alpha, 10, Additive, 1)] _DstBlend ("Blend", Float) = 10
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
            Name "PortalCloud"
            Tags { "LightMode" = "UniversalForward" }

            // Colour is premultiplied, so one blend setting switches alpha and additive.
            Blend One [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _ _PORTAL_RAMP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Staging/GroundFog/FogNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _MouthRadius;
                float _Height;
                float _Flare;
                float _MouthDroop;
                float _Wobble;
                float _WobbleScale;
                float _WobbleSpeed;
                float _LayerCount;
                float _InnerScale;
                float _Depth;
                float _Dither;
                float _SwirlSpeed;
                float _LayerSpeedUp;
                float _CounterRotate;
                float _CoreSpinUp;
                float _SpinUpCycle;
                float _Twist;
                float _Arms;
                float _ArmStrength;
                float _NoiseScale;
                float _RadialScale;
                float _Warp;
                float _Inflow;
                float _Morph;
                float _Coverage;
                float _LayerThin;
                float _EdgeSoftness;
                float _Bands;
                float _Opacity;
                half4 _RimColor;
                half4 _MidColor;
                half4 _CoreColor;
                float _ColorByLayer;
                float _ColorBands;
                float _RampIntensity;
                half4 _EdgeColor;
                float _EdgeWidth;
                float _ApexGlow;
                float _PulseSpeed;
                float _PulseAmount;
                float _FogAmount;
                float _PhaseOrder;
                float _PhaseStagger;
                float _PhaseGrow;
                float _PhaseDrop;
                float _PhaseWash;
                float _MouthFade;
                float _ApexFade;
                float _GrazingFade;
                float _SoftDistance;
                float _NearFade;
                float _DstBlend;
            CBUFFER_END

            TEXTURE2D(_RampTex); SAMPLER(sampler_RampTex);

            #include "Assets/_Staging/PortalCloud/PortalCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 surface : TEXCOORD1;  // x around, y apex..mouth, z layer (0 rim .. 1 core), w layer phase
                float layerIndex : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            // Each shell opens on its own window of the portal phase. Order picks
            // which shell leads (rim, core, or out from the middle); stagger spreads
            // the windows apart.
            float LayerPhase(float layer01)
            {
                float key = abs(_PhaseOrder - layer01) / max(max(_PhaseOrder, 1.0 - _PhaseOrder), 1e-3);
                float stagger = min(_PhaseStagger, 0.95);
                float window = saturate((_PortalPhase - key * stagger) / (1.0 - stagger));
                return smoothstep(0.0, 1.0, window);
            }

            // Noise on a circle whose centre slides with the apex..mouth position:
            // seamless around, and inflow is that slide moving over time.
            float PortalDensity(float a, float s, float2 offset)
            {
                float flow = s * _RadialScale + _Inflow * _PortalTime;
                float2 p = float2(cos(a), sin(a)) * _NoiseScale + float2(flow, flow * 0.61) + _PortalSeed.xy + offset;
                float density = FogDensityAt(p, _PortalTime, 1.0, _Warp, float2(_Morph, _Morph * 0.7));
                float arms = cos(_Arms * a) * 0.5 * _ArmStrength * step(0.5, _Arms);
                return density + arms;
            }

            // Spin-up turns the core faster than the rim. Left running, that winds
            // the pattern into ever-tighter spirals, so the wind resets every cycle
            // and two half-cycle-apart samples crossfade over the reset (flowmap trick).
            float SpunDensity(float a, float s, float turns, float phase, float2 offset)
            {
                return PortalDensity(a + TWO_PI * turns * phase * (1.0 - s), s, offset);
            }

            half3 GradientColor(float t)
            {
                t = PortalPosterise(t, _ColorBands);
                #if defined(_PORTAL_RAMP)
                    return SAMPLE_TEXTURE2D_LOD(_RampTex, sampler_RampTex, float2(t, 0.5), 0).rgb * _RampIntensity;
                #else
                    return PortalGradient(t, _RimColor.rgb, _MidColor.rgb, _CoreColor.rgb, 0.5);
                #endif
            }

            Varyings vert(Attributes v, uint instanceID : SV_InstanceID)
            {
                Varyings o = (Varyings)0;

                float layerIndex = _LayerCount - 1.0 - instanceID;
                float layer01 = (layerIndex + 0.5) / _LayerCount;
                float layerPhase = LayerPhase(layer01);

                float u = v.positionOS.x;
                float s = max(v.positionOS.y, 1e-4);
                float angle = u * TWO_PI;
                float2 dir = float2(cos(angle), sin(angle));

                float shell = lerp(1.0, _InnerScale, layer01) * lerp(_PhaseGrow, 1.0, layerPhase);
                float wobbleNoise = FogValueNoise(dir * _WobbleScale + _PortalSeed.xy + _PortalTime * _WobbleSpeed);
                float wobble = 1.0 + _Wobble * s * (wobbleNoise - 0.5) * 2.0;
                float radius = _MouthRadius * pow(s, _Flare) * shell * wobble;
                float y = (_Height * (1.0 - s) - _MouthDroop * s * s * s * s) * shell + layer01 * _Depth + (1.0 - layerPhase) * _PhaseDrop;

                float3 positionOS = float3(dir.x * radius, y, dir.y * radius);
                o.positionWS = mul(_PortalToWorld, float4(positionOS, 1.0)).xyz;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.surface = float4(u, s, layer01, layerPhase);
                o.layerIndex = layerIndex;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float s = i.surface.y;
                float layer01 = i.surface.z;
                float layerPhase = i.surface.w;

                float way = lerp(1.0, 1.0 - 2.0 * fmod(i.layerIndex, 2.0), _CounterRotate);
                float spin = _SwirlSpeed * (1.0 + _LayerSpeedUp * layer01) * way;
                float a = i.surface.x * TWO_PI + TWO_PI * (frac(spin * _PortalTime) + _Twist * s);

                float cycleLength = max(_SpinUpCycle, 0.1);
                float turns = _SwirlSpeed * _CoreSpinUp * cycleLength * way;
                float cycle = _PortalTime / cycleLength;
                float phaseA = frac(cycle);
                float density = SpunDensity(a, s, turns, phaseA, float2(0.0, 0.0));
                UNITY_BRANCH
                if (_CoreSpinUp > 0.0)
                {
                    float densityB = SpunDensity(a, s, turns, frac(cycle + 0.5), float2(3.1, 1.7));
                    density = lerp(densityB, density, 1.0 - abs(1.0 - 2.0 * phaseA));
                }

                float dither = (FogIGN(i.positionCS.xy) - 0.5) * _Dither / _LayerCount;
                float threshold = _Coverage + layer01 * _LayerThin + (1.0 - layerPhase) * _PhaseWash + dither;
                float shape = saturate((density - threshold) / _EdgeSoftness);
                shape = PortalPosterise(shape, _Bands);

                float t = lerp(1.0 - s, layer01, _ColorByLayer);
                half3 color = GradientColor(t);
                float edge = 1.0 - saturate((density - threshold) / _EdgeWidth);
                color += _EdgeColor.rgb * edge;
                color += _CoreColor.rgb * _ApexGlow * pow(1.0 - s, 3.0) * layer01;
                color *= 1.0 + _PulseAmount * sin(TWO_PI * (frac(_PulseSpeed * _PortalTime) - s));
                color = lerp(color, MixFog(color, i.fogFactor), _FogAmount);

                float mouth = 1.0 - smoothstep(1.0 - _MouthFade, 1.0, s);
                float apex = smoothstep(0.0, _ApexFade, s);

                // Shells seen edge-on read as hard lines; fade them by how squarely they face the camera.
                float3 normalWS = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                float3 viewWS = normalize(GetCameraPositionWS() - i.positionWS);
                float facing = abs(dot(normalWS, viewWS));
                float grazing = lerp(1.0, smoothstep(0.0, 0.5, facing), _GrazingFade);

                // The portal doesn't write depth, so reading the scene depth here is safe.
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragEye = -TransformWorldToView(i.positionWS).z;
                float soft = saturate((sceneEye - fragEye) / max(_SoftDistance, 1e-3));
                float near = saturate(fragEye / max(_NearFade, 1e-3));

                // Per-layer alpha chosen so a view through every shell reaches _Opacity.
                float layerAlpha = 1.0 - pow(1.0 - min(_Opacity, 0.999), 1.0 / _LayerCount);
                float alpha = shape * layerAlpha * mouth * apex * grazing * soft * near * saturate(layerPhase * 3.0);

                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
