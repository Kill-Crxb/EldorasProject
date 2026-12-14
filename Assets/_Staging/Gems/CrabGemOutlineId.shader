// Puts a transparent gem into the depth and normals prepass so ToonOutlineFeature draws its lines.
//
// The prepass only draws opaque queues, and the gem shaders are transparent, so they never reach it. Add this
// material as an extra slot after the gem's own (the renderer draws its mesh once more with it). It has no colour
// pass, so it draws nothing on screen: it only writes the gem's front faces, normals and Object ID into the
// prepass textures. Depth priming is off on PC_Renderer, so the gem's own passes still see the camera's depth
// buffer and the back faces keep glowing through.
//
// Unity 6 / URP 17.

Shader "Crab/GemOutlineId"
{
    Properties
    {
        _ObjectID ("Object ID (for edge lines)", Range(0, 1)) = 0.9
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _ObjectID;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS   : TEXCOORD0;
        };

        Varyings OutlineIdVertex(Attributes IN)
        {
            Varyings OUT = (Varyings)0;
            OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
            OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
            return OUT;
        }
        ENDHLSL

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineIdVertex
            #pragma fragment DepthFragment

            half4 DepthFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineIdVertex
            #pragma fragment DepthNormalsFragment

            half4 DepthNormalsFragment(Varyings IN) : SV_Target
            {
                return half4(normalize(IN.normalWS), _ObjectID);
            }
            ENDHLSL
        }
    }

    // No FallBack: a fallback would add a colour pass and paint the gem opaque.
}
