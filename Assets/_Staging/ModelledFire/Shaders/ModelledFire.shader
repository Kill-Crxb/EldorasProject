// Modelled flame (Simon Trümpler, Sketch 20; VFX_Master_List B01). The density of merged soft circles, cut into
// three flat tones with a hard outer edge. ModelledFire drives everything through a property block, so one material
// serves every fire; the density comes from the rig's listed circles (Live), the runtime flipbook atlas (Flipbook)
// or is worked out here from time (Procedural).
//
// Pass 0 draws the fire. Pass 1 writes raw density for FlameFlipbook; its light mode is one URP never draws.

Shader "Crab/ModelledFire"
{
    Properties
    {
        [HideInInspector] _Atlas ("Atlas", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlameDensity.hlsl"
        ENDHLSL

        Pass
        {
            Name "Fire"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);

            float4 _Flip;      // columns, rows, fps
            float _Source;     // 0 live, 1 flipbook, 2 procedural
            float _Billboard;
            float4 _Lean;      // world offset of the top edge; the base stays put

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

            // Turns about world up only, so a fire on a slope still stands straight.
            float3 BillboardPosition(float3 positionOS)
            {
                float4x4 m = GetObjectToWorldMatrix();
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float2 scale = float2(length(m._m00_m10_m20), length(m._m01_m11_m21));
                float3 toCamera = GetCameraPositionWS() - centre;
                toCamera.y = 0;
                float3 right = normalize(cross(toCamera, float3(0, 1, 0)) + float3(1e-5, 0, 0));
                return centre + right * positionOS.x * scale.x + float3(0, 1, 0) * positionOS.y * scale.y;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = _Billboard > 0.5 ? BillboardPosition(input.positionOS.xyz) : TransformObjectToWorld(input.positionOS.xyz);
                positionWS += _Lean.xyz * saturate(input.positionOS.y + 0.5);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                return output;
            }

            float FlipbookDensity(float2 uv, float time)
            {
                float frames = _Flip.x * _Flip.y;
                float frame = floor(fmod(time * _Flip.z, frames));
                float2 cell = float2(fmod(frame, _Flip.x), floor(frame / _Flip.x));
                return SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, (cell + uv) / _Flip.xy).r;
            }

            float Density(float2 uv)
            {
                float time = _Time.y + _TimeOffset;
                [branch] if (_Source < 0.5) return ListedDensity(uv);
                [branch] if (_Source < 1.5) return FlipbookDensity(uv, time);
                return ProceduralDensity(uv, time);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 cells = float2(_PixelCells * _FlameC.w, _PixelCells);
                uv = _PixelCells > 0.5 ? (floor(uv * cells) + 0.5) / cells : uv;

                return FlameTone(Density(uv) * (1.0 - _Steps.w * uv.y));
            }
            ENDHLSL
        }

        Pass
        {
            Name "FlameDensity"
            Tags { "LightMode" = "FlameDensity" }
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex VertDensity
            #pragma fragment FragDensity

            struct DensityVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DensityVaryings VertDensity(uint vertexID : SV_VertexID)
            {
                DensityVaryings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                output.uv = GetFullScreenTriangleTexCoord(vertexID);
                return output;
            }

            float4 FragDensity(DensityVaryings input) : SV_Target
            {
                return ListedDensity(input.uv);
            }
            ENDHLSL
        }
    }
}
