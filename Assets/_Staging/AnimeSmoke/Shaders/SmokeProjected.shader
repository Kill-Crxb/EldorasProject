// Smoke take C: the fire's projected take (E) for smoke. Every puff is a world sphere; along each view ray the
// puffs' soft circles are summed on one camera-facing card that AnimeSmoke fits round the cloud every frame, so the
// puffs merge into one blobby surface with no seams. Each puff's radius is pushed in and out by noise taken in its
// own turned frame, so its outline spins with it, and world noise eats into the edge.
//
// The surface normal is each puff's entry-point normal, blended by how much that puff adds, so merged puffs shade
// as one rounded mass; the main light cuts it into the flat tones. Writes its own depth.

Shader "Crab/SmokeProjected"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "SmokeCommon.hlsl"

        float4 _SmokeBounds;                  // centre, radius of the sphere round every puff

        struct Attributes
        {
            float4 positionOS : POSITION;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
        };

        struct SmokeHit
        {
            float density;
            float front;
            float3 normalWS;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 right = UNITY_MATRIX_V[0].xyz;
            float3 up = UNITY_MATRIX_V[1].xyz;
            float size = _SmokeBounds.w * 2.0;
            output.positionWS = _SmokeBounds.xyz + (right * input.positionOS.x + up * input.positionOS.y) * size;
            output.positionCS = TransformWorldToHClip(output.positionWS);
            return output;
        }

        SmokeHit SumPuffs(float3 origin, float3 direction)
        {
            float density = 0;
            float frontSum = 0;
            float3 normalSum = 0;
            int count = (int)_PuffCount;
            [loop] for (int i = 0; i < count; i++)
            {
                float4 puff = _Puffs[i];
                float along = dot(puff.xyz - origin, direction);
                float3 side = origin + direction * along - puff.xyz;
                float miss = dot(side, side);
                float3 sideLocal = SpinVector(side * rsqrt(max(miss, 1e-8)), _PuffSpins[i]);
                float radius = puff.w * (1.0 + PuffNoise(sideLocal) * _SmokeNoise.x);
                float radiusSquared = max(radius * radius, 1e-5);
                float q = saturate(1.0 - miss / radiusSquared);
                float add = q * q * (along > 0 ? 1.0 : 0.0);

                float entry = along - sqrt(max(radiusSquared - miss, 0));
                float3 entryWS = origin + direction * entry;
                density += add;
                frontSum += max(entry, 0) * add;
                normalSum += (entryWS - puff.xyz) / max(radius, 1e-4) * add;
            }

            SmokeHit hit;
            hit.density = density;
            hit.front = frontSum / max(density, 1e-5);
            hit.normalWS = normalize(normalSum + float3(0, 1e-5, 0));
            return hit;
        }

        SmokeHit Trace(Varyings input, out float3 origin, out float3 direction)
        {
            origin = GetCameraPositionWS();
            direction = normalize(input.positionWS - origin);
            SmokeHit hit = SumPuffs(origin, direction);
            hit.density -= Erosion(origin + direction * hit.front);
            clip(hit.density - _SmokeToon.z);
            return hit;
        }

        half4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float3 origin;
            float3 direction;
            SmokeHit hit = Trace(input, origin, direction);
            depth = RayDepth(origin, direction, hit.front);
            half3 colour = SmokeTone(hit.normalWS);
            colour = MixFog(colour, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
            return half4(colour, 1);
        }

        half4 FragDepth(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float3 origin;
            float3 direction;
            SmokeHit hit = Trace(input, origin, direction);
            depth = RayDepth(origin, direction, hit.front);
            return 0;
        }

        half4 FragDepthNormals(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float3 origin;
            float3 direction;
            SmokeHit hit = Trace(input, origin, direction);
            depth = RayDepth(origin, direction, hit.front);
            return half4(hit.normalWS, _SmokeOutline);
        }
        ENDHLSL

        Pass
        {
            Name "SmokeProjected"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
            Cull Off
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
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepthNormals
            ENDHLSL
        }
    }
}
