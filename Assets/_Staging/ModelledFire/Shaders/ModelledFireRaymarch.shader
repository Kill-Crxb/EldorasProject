// Real-3D fire (take G): marches the view ray through the fire's density grid (FireVolume.compute) inside a box
// fitted to the fire. The flame is a true 3D surface: it has the same shape from every angle, cuts into walls and
// characters where it actually meets them, and writes that depth.
//
// Rising, tall noise drags each sample upward into tongues, and finer noise eats into it, the same burn as the
// projected take but in 3D. Toon tones come from how dense the fire gets just inside its surface: a thin skin
// shows the rim, a thicker one the body, a deep one the core.

Shader "Crab/ModelledFireRaymarch"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlameDensity.hlsl"
        #include "FlameNoise.hlsl"

        TEXTURE3D(_Density);
        SAMPLER(sampler_Density);
        float4 _BoundsMin;
        float4 _BoundsMax;
        float4 _Warp;      // lift metres, cells per metre, climb metres per second, erosion
        float4 _March;     // steps, how far past the surface tones are read (metres)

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

        float SampleFire(float3 p)
        {
            float3 burn = (p - float3(0, _Time.y * _Warp.z, 0)) * _Warp.y * float3(1, 0.4, 1);
            float lift = FlameNoise(burn) * 0.5 + 0.5;
            float3 uvw = (p - float3(0, lift * _Warp.x, 0) - _BoundsMin.xyz) / (_BoundsMax.xyz - _BoundsMin.xyz);
            float density = SAMPLE_TEXTURE3D_LOD(_Density, sampler_Density, uvw, 0).r;
            return density - (FlameNoise(burn * 2.7 + 5.1) * 0.5 + 0.5) * _Warp.w;
        }

        // (distance to the surface, densest sample just inside it). Distance below 0 is a miss.
        float2 March(float3 positionWS)
        {
            float3 origin = GetCameraPositionWS();
            float3 direction = normalize(positionWS - origin);
            float3 inverse = 1.0 / direction;
            float3 t0 = (_BoundsMin.xyz - origin) * inverse;
            float3 t1 = (_BoundsMax.xyz - origin) * inverse;
            float3 nearSide = min(t0, t1);
            float3 farSide = max(t0, t1);
            float enter = max(max(max(nearSide.x, nearSide.y), nearSide.z), 0);
            float leave = min(min(farSide.x, farSide.y), farSide.z);

            int steps = (int)_March.x;
            float stepLength = max(leave - enter, 0) / steps;
            float hit = -1;
            float peak = 0;
            [loop] for (int i = 0; i < steps; i++)
            {
                float t = enter + (i + 0.5) * stepLength;
                float density = SampleFire(origin + direction * t);
                hit = hit < 0 && density > _Steps.z ? t : hit;
                peak = hit >= 0 ? max(peak, density) : peak;
                [branch] if (hit >= 0 && t > hit + _March.y) break;
            }

            return float2(hit, peak);
        }

        float SurfaceDepth(float3 positionWS, float hit)
        {
            float3 origin = GetCameraPositionWS();
            float4 surfaceCS = TransformWorldToHClip(origin + normalize(positionWS - origin) * hit);
            float depth = surfaceCS.z / surfaceCS.w;
            #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
            depth = depth * 0.5 + 0.5;
            #endif
            return depth;
        }

        half4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float2 fire = March(input.positionWS);
            clip(fire.x);
            depth = SurfaceDepth(input.positionWS, fire.x);
            half4 colour = FlameTone(fire.y);
            colour.rgb = MixFog(colour.rgb, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
            return colour;
        }

        half4 FragDepth(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float2 fire = March(input.positionWS);
            clip(fire.x);
            depth = SurfaceDepth(input.positionWS, fire.x);
            return 0;
        }

        // Object ID 1 is ToonOutlinePost's no-line ID: lines behind the fire stop at it, and it gets none itself.
        half4 FragDepthNormals(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float2 fire = March(input.positionWS);
            clip(fire.x);
            depth = SurfaceDepth(input.positionWS, fire.x);
            return half4(normalize(GetCameraPositionWS() - input.positionWS), 1.0);
        }
        ENDHLSL

        // Front faces culled, so the march still runs with the camera inside the box.
        Pass
        {
            Name "FireRaymarch"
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
