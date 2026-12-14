// Smoke take D: real 3D. AnimeSmoke splats the puffs into a density grid (the fire's FireVolume.compute) and this
// marches the view ray through it inside a box fitted to the cloud. The first step past the edge density is refined
// to the surface, its normal is the grid's slope there, and the main light cuts that into the flat tones. A true
// surface from every side, cut by walls where it meets them; writes its depth.

Shader "Crab/SmokeRaymarch"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "SmokeCommon.hlsl"

        #define SMOKE_REFINE_STEPS 4
        #define SMOKE_SLOPE_CELLS 64.0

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

        // Distance to the surface along the ray; below 0 is a miss.
        float MarchSurface(float3 origin, float3 direction)
        {
            float2 span = BoxSpan(origin, direction, _BoundsMin.xyz, _BoundsMax.xyz);
            int steps = (int)_SmokeFog.w;
            float stepLength = max(span.y - span.x, 0) / steps;
            float hit = -1;
            [loop] for (int i = 0; i < steps; i++)
            {
                float t = span.x + (i + 0.5) * stepLength;
                [branch] if (GridDensity(origin + direction * t) > _SmokeToon.z)
                {
                    hit = t;
                    break;
                }
            }

            // Halve the last step towards the edge, so the surface doesn't show the step bands. One return only:
            // an early return after the loop failed to compile on one platform (uninitialised MarchSurface).
            bool found = hit >= 0;
            float outside = hit - stepLength;
            [unroll] for (int k = 0; k < SMOKE_REFINE_STEPS; k++)
            {
                float middle = (outside + hit) * 0.5;
                bool inside = GridDensity(origin + direction * middle) > _SmokeToon.z;
                hit = inside ? middle : hit;
                outside = inside ? outside : middle;
            }
            return found ? hit : -1;
        }

        float3 GridNormal(float3 positionWS)
        {
            float e = length(_BoundsMax.xyz - _BoundsMin.xyz) / SMOKE_SLOPE_CELLS;
            float3 slope;
            slope.x = GridDensity(positionWS + float3(e, 0, 0)) - GridDensity(positionWS - float3(e, 0, 0));
            slope.y = GridDensity(positionWS + float3(0, e, 0)) - GridDensity(positionWS - float3(0, e, 0));
            slope.z = GridDensity(positionWS + float3(0, 0, e)) - GridDensity(positionWS - float3(0, 0, e));
            return normalize(-slope + float3(0, 1e-5, 0));
        }

        float Trace(Varyings input, out float3 origin, out float3 direction)
        {
            origin = GetCameraPositionWS();
            direction = normalize(input.positionWS - origin);
            float hit = MarchSurface(origin, direction);
            clip(hit);
            return hit;
        }

        half4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float3 origin;
            float3 direction;
            float hit = Trace(input, origin, direction);
            depth = RayDepth(origin, direction, hit);
            half3 colour = SmokeTone(GridNormal(origin + direction * hit));
            colour = MixFog(colour, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
            return half4(colour, 1);
        }

        half4 FragDepth(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float3 origin;
            float3 direction;
            float hit = Trace(input, origin, direction);
            depth = RayDepth(origin, direction, hit);
            return 0;
        }

        half4 FragDepthNormals(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float3 origin;
            float3 direction;
            float hit = Trace(input, origin, direction);
            depth = RayDepth(origin, direction, hit);
            return half4(GridNormal(origin + direction * hit), _SmokeOutline);
        }
        ENDHLSL

        // Front faces culled, so the march still runs with the camera inside the box.
        Pass
        {
            Name "SmokeRaymarch"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Front
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepthNormals
            ENDHLSL
        }
    }
}
