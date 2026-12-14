// Volume take E: the modelled flame's circles as world spheres, summed along each view ray on one camera-facing
// card that VolumeFire fits around them every frame. Same three tones and hard edge as the card fire, but the shape
// is right from every side and a moving fire's older spheres stay behind as a trail.
//
// The depth and depth-normals passes cut the same shape, so the fire hides what is behind it in the depth and
// normals textures. They write object ID 1 (ToonOutlinePost's no-line ID): edge lines behind the fire stop at it,
// and the fire gets no lines of its own.
//
// The burn noise is the built-in value noise, or a tiling texture laid on the card's plane (the profile's Burn
// Texture, from VFX Generics Noise): a cellular texture's creases give sharper licking tongues than value noise.

Shader "Crab/ModelledFireVolume"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlameDensity.hlsl"
        #include "FlameNoise.hlsl"
        #include "../../AnimeTiming/Shaders/VfxClock.hlsl"

        float4 _Bounds;    // centre, radius of the sphere around every flame sphere
        float _CellSize;   // pixelation cell in metres, 0 off
        float4 _Warp;      // lift metres, cells per metre, climb metres per second, erosion
        float4 _Burn;      // texture on (1) or built-in noise (0), texture repeats per noise cell
        TEXTURE2D(_BurnTex);
        SAMPLER(sampler_BurnTex);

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
            float3 right = UNITY_MATRIX_V[0].xyz;
            float3 up = UNITY_MATRIX_V[1].xyz;
            float size = _Bounds.w * 2.0;
            output.positionWS = _Bounds.xyz + (right * input.positionOS.x + up * input.positionOS.y) * size;
            output.positionCS = TransformWorldToHClip(output.positionWS);
            return output;
        }

        // Pixelation snaps the card point to a world-sized grid in the card's plane, so cells keep their size
        // as the card grows and shrinks around a trail.
        float3 Pixelate(float3 positionWS)
        {
            float3 right = UNITY_MATRIX_V[0].xyz;
            float3 up = UNITY_MATRIX_V[1].xyz;
            float3 offset = positionWS - _Bounds.xyz;
            float2 plane = float2(dot(offset, right), dot(offset, up));
            plane = (floor(plane / _CellSize) + 0.5) * _CellSize;
            float3 snapped = _Bounds.xyz + right * plane.x + up * plane.y;
            return _CellSize > 0 ? snapped : positionWS;
        }

        // Burning, not wobbling: noise stretched tall and climbing fast, so it makes vertical streaks. Each point
        // looks up the flame from below itself by the streak's strength, which pulls the flame up into tongues;
        // finer climbing noise is then eaten out of the density, tearing the edges and breaking tongues off.
        float3 BurnPoint(float3 positionWS)
        {
            float3 climb = float3(0, VfxTime() * _Warp.z, 0);
            return (positionWS - climb) * _Warp.y * float3(1, 0.4, 1);
        }

        // -1..1 like FlameNoise. The texture is read on the card's plane (across, up), so it climbs with the burn point.
        float BurnNoise(float3 burn)
        {
            [branch] if (_Burn.x < 0.5) return FlameNoise(burn);
            float2 uv = float2(dot(burn, UNITY_MATRIX_V[0].xyz), burn.y + burn.z * 0.37) * _Burn.y;
            return SAMPLE_TEXTURE2D_LOD(_BurnTex, sampler_BurnTex, uv, 0).r * 2.0 - 1.0;
        }

        // (density, front distance along the view ray)
        float2 FireDensity(Varyings input)
        {
            float3 origin = GetCameraPositionWS();
            float3 positionWS = Pixelate(input.positionWS);
            float3 burn = BurnPoint(positionWS);
            float lift = BurnNoise(burn) * 0.5 + 0.5;
            float sway = BurnNoise(burn + 23.7);
            float3 right = UNITY_MATRIX_V[0].xyz;
            float3 lookup = positionWS - float3(0, lift * _Warp.x, 0) + right * sway * _Warp.x * 0.3;

            float2 fire = ProjectedDensity(origin, normalize(lookup - origin));
            fire.x -= (BurnNoise(burn * 2.7 + 5.1) * 0.5 + 0.5) * _Warp.w;
            return fire;
        }

        // Depth of the flame's front along this pixel's own view ray.
        float FrontDepth(Varyings input, float front)
        {
            float3 origin = GetCameraPositionWS();
            float3 frontWS = origin + normalize(input.positionWS - origin) * front;
            float4 frontCS = TransformWorldToHClip(frontWS);
            float depth = frontCS.z / frontCS.w;
            #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
            depth = depth * 0.5 + 0.5;
            #endif
            return depth;
        }

        half4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float2 fire = FireDensity(input);
            depth = FrontDepth(input, fire.y);
            half4 colour = FlameTone(fire.x);
            colour.rgb = MixFog(colour.rgb, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
            return colour;
        }

        half4 FragDepth(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float2 fire = FireDensity(input);
            clip(fire.x - _Steps.z);
            depth = FrontDepth(input, fire.y);
            return 0;
        }

        half4 FragDepthNormals(Varyings input, out float depth : SV_Depth) : SV_Target
        {
            float2 fire = FireDensity(input);
            clip(fire.x - _Steps.z);
            depth = FrontDepth(input, fire.y);
            return half4(normalize(GetCameraPositionWS() - input.positionWS), 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "FireVolume"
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
