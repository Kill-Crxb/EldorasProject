// Edge lines for the stylised gems, after the Line Art in the YouTuber's crystal.blend:
//   Line Art   every hard edge (crease 174.7°), visible edges only, radius 0.0055 → 1.1 cm wide
//   Tint       gradient from an empty at the crystal's upper left, radius 1.2: cyan at 80% near it,
//              deep blue far away (B-spline ramp, 0.227 → 0.773)
//   Dash, Noise  tiny gaps and jitter; not ported, they barely show
//
// The mesh is built by GemEdgeMesh (one quad per hard edge, corners on the endpoints). Here each quad is
// spread to a constant width across the view, and dropped when both faces of its edge point away: on a
// convex gem those are exactly the edges Line Art hides. Drawn after the gem (queue 3001), nudged toward
// the camera like Line Art's stroke depth offset.
//
// Hue Shift and Saturation match the gem type's Crab/GemStylised material (GemSetupTool sets both).
//
// Unity 6 / URP 17.

Shader "Crab/GemEdges"
{
    Properties
    {
        _HueShift ("Hue Shift (0 = blue)", Range(0, 1)) = 0
        _Saturation ("Saturation", Range(0, 2)) = 1

        [Header(Line)][Space(4)]
        _Width ("Width", Range(0, 0.05)) = 0.011
        _DepthOffset ("Depth Offset (toward camera)", Range(0, 0.2)) = 0.05

        [Header(Tint Gradient)][Space(4)]
        _NearColor ("Near (alpha = opacity)", Color) = (0.281, 0.965, 1, 0.8)
        _FarColor ("Far (alpha = opacity)", Color) = (0.022, 0, 0.677, 1)
        _TintCentre ("Centre (object space)", Vector) = (-0.418, 0.478, 0, 0)
        _TintRadius ("Radius", Float) = 1.2
        _RampStart ("Ramp Start", Range(0, 1)) = 0.227
        _RampEnd ("Ramp End", Range(0, 1)) = 0.773
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+1"
        }

        Pass
        {
            Name "GemEdges"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EdgeVertex
            #pragma fragment EdgeFragment
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half   _HueShift;
                half   _Saturation;
                float  _Width;
                float  _DepthOffset;
                half4  _NearColor;
                half4  _FarColor;
                float4 _TintCentre;
                float  _TintRadius;
                half   _RampStart;
                half   _RampEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 side       : TEXCOORD0;
                float3 otherOS    : TEXCOORD1;
                float3 normalA    : TEXCOORD2;
                float3 normalB    : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  colour     : TEXCOORD0;
                half   fog        : TEXCOORD1;
            };

            half3 ShiftHue(half3 colour)
            {
                half3 hsv = RgbToHsv(colour);
                hsv.x = frac(hsv.x + _HueShift);
                hsv.y = saturate(hsv.y * _Saturation);
                return HsvToRgb(hsv);
            }

            Varyings EdgeVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;

                // Spread across the view: perpendicular to the edge on screen, extended half a width past each
                // end so neighbouring edges join at the corners.
                float3 positionVS = TransformWorldToView(TransformObjectToWorld(IN.positionOS.xyz));
                float3 otherVS = TransformWorldToView(TransformObjectToWorld(IN.otherOS));
                float2 along = otherVS.xy - positionVS.xy;
                along = dot(along, along) > 1e-10 ? normalize(along) : float2(1, 0);
                float2 across = float2(-along.y, along.x);
                float halfWidth = _Width * 0.5;
                positionVS.xy += across * IN.side.x * halfWidth - along * halfWidth;
                positionVS.z += _DepthOffset;

                // Hidden when both faces point away from the camera.
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 viewWS = GetWorldSpaceViewDir(positionWS);
                float facingA = dot(TransformObjectToWorldNormal(IN.normalA), viewWS);
                float facingB = dot(TransformObjectToWorldNormal(IN.normalB), viewWS);
                float hidden = step(max(facingA, facingB), 0.0);

                OUT.positionCS = TransformWViewToHClip(positionVS);
                OUT.positionCS = lerp(OUT.positionCS, float4(0, 0, -1, 1), hidden);

                // Tint: distance from the gradient centre, through Line Art's B-spline ramp.
                half t = saturate((distance(IN.positionOS.xyz, _TintCentre.xyz) / _TintRadius - _RampStart) / max(_RampEnd - _RampStart, 1e-4));
                t = t * t * (3.0 - 2.0 * t);
                half4 colour = lerp(_NearColor, _FarColor, t);
                OUT.colour = half4(ShiftHue(colour.rgb), colour.a);
                OUT.fog = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 EdgeFragment(Varyings IN) : SV_Target
            {
                return half4(MixFog(IN.colour.rgb, IN.fog), IN.colour.a);
            }
            ENDHLSL
        }
    }

    // No FallBack, same as FlatToon: a silent fallback hides compile errors.
}
