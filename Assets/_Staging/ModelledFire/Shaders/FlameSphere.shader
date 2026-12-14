// Volume take F: one flame shape per circle, drawn solid with depth so neighbours merge where they meet. The tone
// comes from which way the surface faces: hot core where it faces the camera, body further out, rim at the edges.
// That keeps a round, lit-from-inside read from every side, where flat layers read as a sticker.
//
// Each instance is a sphere turned so its Y follows the flame's travel and stretched along it. The leading half is
// pulled out into a tip, and climbing noise pushes the surface in and out and flickers the tone edges.

Shader "Crab/FlameSphere"
{
    Properties
    {
        _CoreColor ("Core", Color) = (1, 0.96, 0.75, 1)
        _BodyColor ("Body", Color) = (1, 0.62, 0.12, 1)
        _RimColor ("Rim", Color) = (0.9, 0.22, 0.05, 1)
        _Facing ("Facing (core, body, flicker)", Vector) = (0.75, 0.4, 0.15, 0)
        _Noise ("Noise (amount in radii, cells per m, climb m/s, tip)", Vector) = (0.35, 3.5, 2.5, 0.8)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FlameSphere"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FlameNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _CoreColor;
            float4 _BodyColor;
            float4 _RimColor;
            float4 _Facing;
            float4 _Noise;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            float Climb(float3 positionWS)
            {
                return FlameNoise((positionWS - float3(0, _Time.y * _Noise.z, 0)) * _Noise.y);
            }

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;

                float3 positionOS = input.positionOS.xyz;
                float3 normalWS = TransformObjectToWorldNormal(normalize(positionOS));
                positionOS.y *= positionOS.y > 0 ? 1.0 + _Noise.w : 1.0;

                float4x4 m = GetObjectToWorldMatrix();
                float radius = length(m._m00_m10_m20) * 0.5;
                float3 positionWS = TransformObjectToWorld(positionOS);
                positionWS += normalWS * Climb(positionWS) * _Noise.x * radius;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                float facing = saturate(dot(normalize(input.normalWS), view)) + Climb(input.positionWS * 1.7) * _Facing.z;

                float3 colour = _RimColor.rgb;
                colour = lerp(colour, _BodyColor.rgb, step(_Facing.y, facing));
                colour = lerp(colour, _CoreColor.rgb, step(_Facing.x, facing));
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
