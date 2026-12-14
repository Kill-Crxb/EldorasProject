// Smoke take B's fog cloud: a local volumetric fog round the sphere puffs. The ground fog marches the whole screen,
// so it can't be placed as one cloud; this marches only a box fitted to the smoke instead. AnimeSmoke splats the
// puffs, blown up by the profile's Fog Inflate, into a density grid, and the ray soaks up fog through it until it
// reaches the scene (the sphere puffs included, from the depth texture). The opacity is then cut into a few flat
// bands, so the fog reads as stepped anime shading rather than a soft gradient.

Shader "Crab/SmokeFog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SmokeFog"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SmokeCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // Distance from the camera to the opaque scene through this pixel.
            float SceneReach(float4 positionCS, float3 origin)
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float rawDepth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif
                float3 sceneWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                return length(sceneWS - origin);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 origin = GetCameraPositionWS();
                float3 direction = normalize(input.positionWS - origin);
                float2 span = BoxSpan(origin, direction, _BoundsMin.xyz, _BoundsMax.xyz);
                span.y = min(span.y, SceneReach(input.positionCS, origin));

                int steps = (int)_SmokeFog.w;
                float stepLength = max(span.y - span.x, 0) / steps;
                float thickness = 0;
                [loop] for (int i = 0; i < steps; i++)
                {
                    float t = span.x + (i + 0.5) * stepLength;
                    thickness += max(GridDensity(origin + direction * t), 0) * stepLength;
                }

                float opacity = 1.0 - exp(-thickness * _SmokeFog.x);
                float bands = max(_SmokeFog.y, 1);
                float banded = floor(opacity * bands + 0.5) / bands;
                return half4(_SmokeFogColor.rgb, banded * _SmokeFog.z * _SmokeFade);
            }
            ENDHLSL
        }
    }
}
