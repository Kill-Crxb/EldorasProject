// Afterimage ghosts: a baked pose drawn in one flat colour with a brighter rim, faded by an ordered dither so it
// stays opaque (no sorting against the fighters) and leaves in held steps. Unlit: a ghost is a drawing, not a body.

Shader "Crab/AnimeGhost"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.3, 0.9, 1.2, 1)
        [HDR] _RimColor ("Rim colour", Color) = (1.5, 2, 2, 1)
        _Rim ("Rim width", Range(0, 1)) = 0.35
        _Fade ("Fade (1 solid, 0 gone)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" "RenderType" = "Opaque" }

        Pass
        {
            Name "AnimeGhost"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _RimColor;
            float _Rim;
            float _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            // 4x4 Bayer threshold, 0..1.
            float Bayer(float2 pixel)
            {
                uint2 p = uint2(pixel) % 4;
                uint index = p.x + p.y * 4;
                static const float table[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                return (table[index] + 0.5) / 16.0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(_Fade - Bayer(input.positionCS.xy));

                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                float facing = saturate(dot(normalize(input.normalWS), view));
                half3 colour = (1.0 - facing) > (1.0 - _Rim) ? _RimColor.rgb : _Color.rgb;
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
