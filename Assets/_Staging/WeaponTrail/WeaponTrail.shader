// Flat anime slash ribbon for WeaponTrail. Unlit, hard-edged, one pixel of anti-aliasing.
//
// uv.x is the sample's age (0 fresh, 1 gone), uv.y runs base (0) to tip (1). As a sample ages its inner
// edge climbs toward the tip, so the ribbon reads as a crescent that thins out behind the blade, with a
// bright core band along the tip edge. Colours and shape come from the profile through a property block,
// so every weapon shares one material.
Shader "Crab/WeaponTrail (Staging)"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1, 1, 1, 0.85)
        [HDR] _CoreColor ("Core Color", Color) = (2, 2, 2, 1)
        _CoreWidth ("Core Width", Range(0, 1)) = 0.15
        _Taper ("Taper", Range(0.25, 4)) = 1.5
        _BaseCut ("Base Cut", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CoreColor;
                half _CoreWidth;
                half _Taper;
                half _BaseCut;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = input.uv.x;
                float span = input.uv.y;
                float aa = fwidth(span);

                float edge = lerp(_BaseCut, 1.0, pow(saturate(age), _Taper));
                float body = smoothstep(edge - aa, edge + aa, span);

                float coreEdge = 1.0 - _CoreWidth * (1.0 - age);
                float core = smoothstep(coreEdge - aa, coreEdge + aa, span);

                half3 color = lerp(_BaseColor.rgb, _CoreColor.rgb, core);
                half alpha = body * lerp(_BaseColor.a, _CoreColor.a, core);
                clip(alpha - 0.001);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
