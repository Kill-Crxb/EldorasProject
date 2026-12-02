// Flat cloud rings collapsing into a portal's mouth. Seen from the ground it
// reads as concentric bands of ink-outlined cloud closing on a glowing core.
// One strip mesh (x = around 0..1, y = across the band 0..1) is drawn
// _RingCount times; SV_InstanceID is the ring. Each ring runs its own cycle:
// born at the rim, it shrinks toward the centre and rises into the funnel, and
// is reborn at the rim when swallowed. Hold parks every ring in its own lane
// instead, still turning. Rotation is per ring (speed, direction, variation),
// so concentric rings can turn at different speeds or against each other. The rings are solid toon shapes, so they
// write depth (alpha-to-coverage for clean edges under MSAA) and overlap sorts
// itself; the portal shells then read them in the depth texture for soft contact.
// Phase, swirl time, placement and seed come from PortalCloudRenderer.

Shader "Crab/PortalRings"
{
    Properties
    {
        [Header(Rings)]
        [IntRange] _RingCount ("Ring Count", Range(2, 24)) = 9
        _OuterRadius ("Outer Radius (m)", Float) = 18
        _BandWidth ("Band Width (of radius)", Range(0.05, 1)) = 0.35
        _CollapseSpeed ("Collapse Speed (lives per s)", Float) = 0.04
        _TunnelSpacing ("Spacing (0 even, 1 tighter toward centre)", Range(0, 1)) = 0
        [ToggleUI] _Hold ("Hold Rings in Place (no collapse)", Float) = 0
        _BaseHeight ("Base Height (m)", Float) = -1
        _Rise ("Rise Into Funnel (m)", Float) = 7

        [Header(Spin)]
        _RingRotate ("Rotate (turns per s, negative reverses)", Float) = 0.02
        _InnerFaster ("Inner Rings Faster", Range(0, 8)) = 3
        _AlternateDirection ("Alternate Ring Directions", Range(0, 1)) = 0
        _SpeedVariation ("Speed Variation per Ring", Range(0, 1)) = 0

        [Header(Billows)]
        [IntRange] _Lobes ("Puffs per Ring", Range(4, 48)) = 14
        _LobeSize ("Puff Size (of radius)", Range(0, 0.4)) = 0.12
        _LobeJitter ("Puff Size Variation", Range(0, 1)) = 0.5
        _InnerLobes ("Inner Edge Puffs", Range(0, 1)) = 0.6

        [Header(Ink)]
        _OutlineColor ("Outline Colour", Color) = (0.05, 0.05, 0.07, 1)
        _OutlineWidth ("Outline Width (m at the rim)", Float) = 0.35
        _InnerOutline ("Inner Edge Outline", Range(0, 1)) = 0.6
        [HDR] _CurlColor ("Curl Colour", Color) = (0.45, 0.45, 0.48, 1)
        _CurlChance ("Curl Chance", Range(0, 1)) = 0.6
        _CurlSize ("Curl Size (of puff)", Range(0.1, 2)) = 0.9
        _CurlTurns ("Curl Turns", Range(0.5, 4)) = 1.6
        _CurlWidth ("Curl Stroke", Range(0.02, 0.45)) = 0.14
        [ToggleUI] _CurlReverse ("Curl Anticlockwise", Float) = 0

        [Header(Tone)]
        _OuterColor ("Outer Colour", Color) = (0.84, 0.84, 0.84, 1)
        _InnerColor ("Inner Colour", Color) = (0.42, 0.42, 0.45, 1)
        [HDR] _CoreColor ("Core Colour", Color) = (1.4, 1.8, 2.6, 1)
        _CoreStart ("Core Starts (0 rim .. 1 centre)", Range(0.05, 0.99)) = 0.8
        _ToneBands ("Tone Bands (0 off)", Range(0, 8)) = 4
        _ShadeColor ("Shade Tint", Color) = (0.78, 0.78, 0.82, 1)
        _ShadeSplit ("Shade Split (inner side of each band)", Range(0, 1)) = 0.35
        _FogAmount ("Scene Fog Influence", Range(0, 1)) = 0.4

        [Header(Fades)]
        _SpawnFade ("Spawn Fade (of life)", Range(0.001, 0.5)) = 0.1
        _SwallowFade ("Swallow Fade (of life)", Range(0.001, 0.5)) = 0.15
        _PhaseGrow ("Start Scale While Opening", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PortalRings"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Off
            AlphaToMask On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Staging/GroundFog/FogNoise.hlsl"
            #include "Assets/_Staging/PortalCloud/PortalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RingCount;
                float _OuterRadius;
                float _BandWidth;
                float _CollapseSpeed;
                float _TunnelSpacing;
                float _Hold;
                float _BaseHeight;
                float _Rise;
                float _RingRotate;
                float _InnerFaster;
                float _AlternateDirection;
                float _SpeedVariation;
                float _Lobes;
                float _LobeSize;
                float _LobeJitter;
                float _InnerLobes;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _InnerOutline;
                half4 _CurlColor;
                float _CurlChance;
                float _CurlSize;
                float _CurlTurns;
                float _CurlWidth;
                float _CurlReverse;
                half4 _OuterColor;
                half4 _InnerColor;
                half4 _CoreColor;
                float _CoreStart;
                float _ToneBands;
                half4 _ShadeColor;
                float _ShadeSplit;
                float _FogAmount;
                float _SpawnFade;
                float _SwallowFade;
                float _PhaseGrow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 strip : TEXCOORD0;   // x around 0..1, y radius (m)
                float4 ring : TEXCOORD1;    // x radius, y band width, z life 0..1, w seed
                float spin : TEXCOORD2;     // pattern turn, radians
                half fogFactor : TEXCOORD3;
            };

            // A round-topped puff across one lobe cell (0..1 in, 0..1 out).
            float Puff(float x)
            {
                float c = 2.0 * x - 1.0;
                return sqrt(saturate(1.0 - c * c));
            }

            Varyings vert(Attributes v, uint instanceID : SV_InstanceID)
            {
                Varyings o = (Varyings)0;

                float lane = (instanceID + 0.5) / _RingCount;
                float cycle = _PortalTime * _CollapseSpeed + lane;
                float life = lerp(frac(cycle), lane, _Hold);
                float reborn = floor(cycle) * (1.0 - _Hold);

                // Rings sit evenly in life, so the radius curve decides the gaps.
                // k = 0 is a straight line (even gaps); higher k shrinks fast at the
                // rim and slow at the centre, closing the inner gaps like a tunnel.
                // The second term pins it to 0 at the end of life.
                float k = _TunnelSpacing * 6.0;
                float shrink = exp2(-k * life) - exp2(-k) * life;

                float grow = lerp(_PhaseGrow, 1.0, _PortalPhase);
                float radius = max(_OuterRadius * shrink * grow, 0.01);
                float band = radius * _BandWidth;
                float lobe = radius * _LobeSize;
                float inner = max(radius - band - lobe * _InnerLobes - _OutlineWidth, 0.0);
                float outer = radius + lobe + _OutlineWidth;
                float r = lerp(inner, outer, v.positionOS.y);

                // Speed is Rotate x (1 + Inner Faster x how far in). How far in must
                // not be multiplied by time while it changes, or the angle runs away:
                // a collapsing ring uses the integral over its life (life^2 / 2c),
                // a held ring has a fixed lane, so lane x time is already exact.
                float way = lerp(1.0, 1.0 - 2.0 * fmod((float)instanceID, 2.0), _AlternateDirection);
                float variation = 1.0 + _SpeedVariation * (FogHash21(float2(instanceID, reborn + 0.5)) * 2.0 - 1.0);
                float inward = lerp(life * life / (2.0 * max(_CollapseSpeed, 1e-4)), lane * _PortalTime, _Hold);
                float turns = _RingRotate * way * variation * (_PortalTime + _InnerFaster * inward);
                float spin = TWO_PI * frac(turns) + instanceID * 2.39996 + reborn * 1.7;

                float angle = v.positionOS.x * TWO_PI;
                float y = _BaseHeight + (1.0 - shrink) * _Rise;
                float3 positionOS = float3(cos(angle) * r, y, sin(angle) * r);
                float3 positionWS = mul(_PortalToWorld, float4(positionOS, 1.0)).xyz;

                o.positionCS = TransformWorldToHClip(positionWS);
                o.strip = float2(v.positionOS.x, r);
                o.ring = float4(radius, band, life, instanceID * 7.13 + reborn * 3.7 + _PortalSeed.x);
                o.spin = spin;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = i.strip.y;
                float radius = i.ring.x;
                float life = i.ring.z;
                float seed = i.ring.w;
                float lobe = radius * _LobeSize;

                // Whole puffs per ring, so the lobe cells meet cleanly across the seam.
                float lobeCoord = i.strip.x * _Lobes + i.spin * _Lobes / TWO_PI;
                float lobeId = floor(lobeCoord);
                float cell = frac(lobeCoord);
                float sizeJitter = 1.0 - _LobeJitter * FogHash21(float2(lobeId, seed));
                float outerEdge = radius + lobe * Puff(cell) * sizeJitter;
                float innerEdge = radius - i.ring.y - lobe * _InnerLobes * Puff(frac(lobeCoord + 0.5));

                float toOuter = outerEdge - r;
                float toInner = r - innerEdge;
                float inside = min(toOuter, toInner);
                float aa = max(fwidth(r), 1e-4);
                float coverage = saturate(inside / aa + 0.5);

                float ringFrac = radius / max(_OuterRadius, 1e-3);
                float outline = _OutlineWidth * sqrt(ringFrac);
                float inkOuter = 1.0 - saturate((toOuter - outline) / aa + 0.5);
                float inkInner = 1.0 - saturate((toInner - outline * _InnerOutline) / aa + 0.5);
                float ink = max(inkOuter, inkInner * step(1e-3, _InnerOutline));

                // Curl stroke: an Archimedean spiral centred in the puff, in metres.
                float2 local = float2((cell - 0.5) * TWO_PI * r / _Lobes, r - (radius + lobe * 0.15));
                float curlRadius = lobe * _CurlSize;
                float spiral = length(local) / max(curlRadius / _CurlTurns, 1e-3) - atan2(local.y, local.x) / TWO_PI * (1.0 - 2.0 * _CurlReverse);
                float spiralAA = min(fwidth(spiral), 0.2);
                float stroke = 1.0 - smoothstep(_CurlWidth - spiralAA, _CurlWidth + spiralAA, abs(frac(spiral) - 0.5));
                float curlOn = step(1.0 - _CurlChance, FogHash21(float2(lobeId + 7.7, seed)));
                float curl = stroke * step(length(local), curlRadius) * curlOn;

                float tone = PortalPosterise(1.0 - ringFrac, _ToneBands);
                half3 color = PortalGradient(tone, _OuterColor.rgb, _InnerColor.rgb, _CoreColor.rgb, _CoreStart);
                float across = saturate((r - innerEdge) / max(outerEdge - innerEdge, 1e-3));
                color *= lerp(_ShadeColor.rgb, half3(1.0, 1.0, 1.0), step(_ShadeSplit, across));
                color = lerp(color, _CurlColor.rgb, curl);
                color = lerp(color, _OutlineColor.rgb, ink);
                color = lerp(color, MixFog(color, i.fogFactor), _FogAmount);

                // Born and swallowed through a screen-door dither, so the depth write stays.
                float spawn = smoothstep(0.0, _SpawnFade, life);
                float swallow = 1.0 - smoothstep(1.0 - _SwallowFade, 1.0, life);
                float visible = lerp(spawn * swallow, 1.0, _Hold) * saturate(_PortalPhase * 2.0);
                clip(visible - FogIGN(i.positionCS.xy) - 1e-3);
                clip(coverage - 0.01);

                return half4(color, coverage);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
