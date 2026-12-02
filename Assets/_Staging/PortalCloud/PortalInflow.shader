// Things being drawn into a portal: dust specks or wind streaks spiralling into
// the mouth. One ribbon mesh (x = side 0..1, y = head 0 .. tail 1) is drawn
// _ParticleCount times; SV_InstanceID is the particle. Each particle lives a
// cycle: spawned somewhere over the outer disc, it spirals inward and up into
// the funnel and is respawned elsewhere when swallowed. The ribbon is traced
// back along the particle's own path, so a long trail bends with the spiral
// (wind) and a short one is a speck (dust). It faces the camera across its
// direction of travel. Phase, swirl time, placement and seed come from
// PortalCloudRenderer.

Shader "Crab/PortalInflow"
{
    Properties
    {
        [Header(Particles)]
        [IntRange] _ParticleCount ("Count", Range(1, 2000)) = 300
        _OuterRadius ("Spawn Radius (m)", Float) = 22
        _SpawnInner ("Spawn Inner Edge (of radius)", Range(0, 1)) = 0.4
        _BaseHeight ("Base Height (m)", Float) = -2
        _HeightScatter ("Height Scatter (m)", Float) = 3
        _Rise ("Rise Into Funnel (m)", Float) = 8

        [Header(Motion)]
        _PullSpeed ("Pull Speed (lives per s)", Float) = 0.12
        _SpeedVariation ("Speed Variation", Range(0, 1)) = 0.4
        _PullEase ("Pull Ease (below 1 accelerates at the centre)", Range(0.2, 3)) = 0.6
        _SwirlTurns ("Swirl (turns per life, sign = way)", Float) = 0.75
        _SwirlTighten ("Swirl Tightening Toward Centre", Range(0.2, 4)) = 1.8

        [Header(Shape)]
        _TrailLength ("Trail Length (of life, 0 = speck)", Range(0, 0.5)) = 0
        _Width ("Width (m)", Float) = 0.12
        _TailTaper ("Tail Taper", Range(0, 1)) = 0.8
        _TailFade ("Tail Fade", Range(0, 1)) = 0.8
        _Softness ("Edge Softness (0 hard toon edge)", Range(0.01, 1)) = 0.5

        [Header(Colour)]
        [HDR] _OuterColor ("Colour at Spawn", Color) = (0.75, 0.70, 0.80, 1)
        [HDR] _InnerColor ("Colour Near Core", Color) = (1.4, 1.8, 2.6, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.8
        _SpawnFade ("Spawn Fade (of life)", Range(0.001, 0.5)) = 0.15
        _SwallowFade ("Swallow Fade (of life)", Range(0.001, 0.5)) = 0.2
        _FogAmount ("Scene Fog Influence", Range(0, 1)) = 0.4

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
            Name "PortalInflow"
            Tags { "LightMode" = "UniversalForward" }

            Blend One [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Staging/GroundFog/FogNoise.hlsl"
            #include "Assets/_Staging/PortalCloud/PortalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ParticleCount;
                float _OuterRadius;
                float _SpawnInner;
                float _BaseHeight;
                float _HeightScatter;
                float _Rise;
                float _PullSpeed;
                float _SpeedVariation;
                float _PullEase;
                float _SwirlTurns;
                float _SwirlTighten;
                float _TrailLength;
                float _Width;
                float _TailTaper;
                float _TailFade;
                float _Softness;
                half4 _OuterColor;
                half4 _InnerColor;
                float _Opacity;
                float _SpawnFade;
                float _SwallowFade;
                float _FogAmount;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ribbon : TEXCOORD0;  // x side -1..1, y head 0 .. tail 1, z life
                half fogFactor : TEXCOORD1;
            };

            // Portal space position of a particle at a point in its life.
            float3 PathPoint(float life, float startRadius, float startAngle, float lift)
            {
                float radius = startRadius * pow(saturate(1.0 - life), _PullEase);
                float angle = startAngle + TWO_PI * _SwirlTurns * pow(saturate(life), _SwirlTighten);
                float y = _BaseHeight + lift + (1.0 - radius / max(_OuterRadius, 1e-3)) * _Rise;
                return float3(cos(angle) * radius, y, sin(angle) * radius);
            }

            float3 SafeNormalize(float3 v)
            {
                return v / max(length(v), 1e-5);
            }

            Varyings vert(Attributes v, uint instanceID : SV_InstanceID)
            {
                Varyings o = (Varyings)0;

                float id = instanceID;
                float rate = _PullSpeed * (1.0 + _SpeedVariation * (FogHash21(float2(id, 7.9)) * 2.0 - 1.0));
                float cycle = _PortalTime * rate + FogHash21(float2(id, 1.3));
                float life = frac(cycle);
                float reborn = floor(cycle) + _PortalSeed.x;

                // A new spot every life. sqrt spreads spawns evenly over the disc's area.
                float startRadius = _OuterRadius * lerp(_SpawnInner, 1.0, sqrt(FogHash21(float2(id, reborn + 3.1))));
                float startAngle = FogHash21(float2(id + 5.5, reborn)) * TWO_PI;
                float lift = (FogHash21(float2(id + 2.7, reborn + 9.4)) - 0.5) * _HeightScatter;

                float along = v.positionOS.y;
                float side = v.positionOS.x * 2.0 - 1.0;
                float lifeAt = max(life - along * _TrailLength, 0.0);
                float3 here = PathPoint(lifeAt, startRadius, startAngle, lift);
                float3 ahead = PathPoint(lifeAt + 0.01, startRadius, startAngle, lift);

                float3 positionWS = mul(_PortalToWorld, float4(here, 1.0)).xyz;
                float3 travel = SafeNormalize(mul((float3x3)_PortalToWorld, ahead - here));
                float3 view = SafeNormalize(GetCameraPositionWS() - positionWS);
                float3 across = SafeNormalize(cross(travel, view));

                // The extra length along travel gives a zero-length trail (a speck) a body.
                float taper = lerp(1.0, 1.0 - along, _TailTaper);
                positionWS += across * side * _Width * 0.5 * taper;
                positionWS += travel * (0.5 - along) * _Width;

                o.positionCS = TransformWorldToHClip(positionWS);
                o.ribbon = float3(side, along, life);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float side = i.ribbon.x;
                float along = i.ribbon.y;
                float life = i.ribbon.z;

                float edge = 1.0 - abs(side);
                float ends = min(along, 1.0 - along) * 2.0;
                float shape = saturate(min(edge, ends) / _Softness);
                shape *= lerp(1.0, 1.0 - along, _TailFade);

                float spawn = smoothstep(0.0, _SpawnFade, life);
                float swallow = 1.0 - smoothstep(1.0 - _SwallowFade, 1.0, life);
                float alpha = shape * spawn * swallow * _Opacity * saturate(_PortalPhase * 2.0);

                half3 color = lerp(_OuterColor.rgb, _InnerColor.rgb, smoothstep(0.3, 1.0, life));
                color = lerp(color, MixFog(color, i.fogFactor), _FogAmount);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
