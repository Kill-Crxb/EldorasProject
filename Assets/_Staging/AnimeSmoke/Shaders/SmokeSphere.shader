// Smoke take A: one instanced sphere mesh per puff (AnimeSmoke draws them). Each vertex starts on its own sphere
// and is pulled onto the union of every puff (UnionDistance), whose smooth-min only rounds the joins where puffs
// cut into each other, so the meshes meet in a soft fillet instead of a crease and the toon tones run across it.
// Away from the joins each puff stays a clean sphere. Merge 0 skips this.
//
// The noise is sampled by direction in the sphere's own object space, and the rig turns every puff about its own
// axis, so the bumps spin with the puff. The bumps push the outline in and out, and tilt the shading only as far as
// the profile's Noise Shading allows (0 keeps the toon bands clean); the main light cuts the normal into flat light,
// mid and shadow tones.
//
// The depth and depth-normals passes write the bumped shape, so ToonOutlinePost draws edge lines round each puff
// where it stands out from the next (switch off with the profile's Outlines).
//
// A dying cloud fades by the ordered dither, or with the profile's Fade Texture by holes opening through each puff
// in clean noise cells, rimmed in the shadow tone. A pillar chain link also dissolves on its own fade (_PuffFades, by
// instance), both ways at once.
//
// The profile's Morph pushes broad, slow lumps and a squash-stretch into each puff after the merge (MorphOffset in
// SmokeCommon), tilting the normal to match, so the puffs read less like perfect balls and still light correctly.
//
// With the profile's Anime Dissolve the puffs die like the explosions' toon smoke balls instead (AnimeSurvive in
// SmokeCommon): eaten through the fade texture's cells and from the silhouette in, with a light edge band, while shadow
// pockets creep across them through the same cells. Each puff's dissolve and sweep come by instance.

Shader "Crab/SmokeSphere"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "SmokeCommon.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        #define SMOKE_MERGE_STEPS 2

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 directionLocal : TEXCOORD2;
            nointerpolation float puffFade : TEXCOORD3;
            nointerpolation float2 anime : TEXCOORD4;   // the puff's dissolve and shadow sweep
        };

        // Radial bumps r = 1 + amount x noise tilt the normal against the noise's slope across the surface.
        float3 BumpedNormal(float3 direction, float bump)
        {
            float3 helper = abs(direction.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
            float3 tangent = normalize(cross(direction, helper));
            float3 bitangent = cross(direction, tangent);
            float slopeU = (PuffNoise(normalize(direction + tangent * SMOKE_NORMAL_STEP)) - bump) / SMOKE_NORMAL_STEP;
            float slopeV = (PuffNoise(normalize(direction + bitangent * SMOKE_NORMAL_STEP)) - bump) / SMOKE_NORMAL_STEP;
            return normalize(direction - (tangent * slopeU + bitangent * slopeV) * _SmokeNoise.x);
        }

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;

            // The rig's matrix is turn x (radius x 2), so dividing by twice the radius leaves the pure turn.
            float4x4 objectToWorld = GetObjectToWorldMatrix();
            float3x3 turn = (float3x3)objectToWorld;
            float radius = length(objectToWorld._m00_m10_m20) * 0.5;
            float3 centre = objectToWorld._m03_m13_m23;

            float3 direction = normalize(input.positionOS.xyz);
            float3 normalWS = normalize(mul(turn, direction));
            float3 positionWS = centre + normalWS * radius;
            [branch] if (_SmokeShape.x > 0)
            {
                float3 slope = normalWS;
                [unroll] for (int k = 0; k < SMOKE_MERGE_STEPS; k++)
                {
                    float gap = UnionDistance(positionWS, slope);
                    positionWS -= slope * gap;
                }
                UnionDistance(positionWS, slope);
                normalWS = slope;
            }

            // The morph after the merge (which would pull it back onto the spheres): pushed out along the surface, with
            // the normal tilted by its slope so the toon bands follow the lumps.
            [branch] if (_SmokeMorph.x > 0 || _SmokeMorph.w > 0)
            {
                #if defined(UNITY_INSTANCING_ENABLED)
                float seed = frac(dot(_PuffSpins[unity_InstanceID].xyz, float3(12.9898, 78.233, 37.719)) * 43.7585);
                #else
                float seed = 0;
                #endif
                float offset = MorphOffset(direction, seed);
                float3 helper = abs(direction.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 tangent = normalize(cross(direction, helper));
                float3 bitangent = cross(direction, tangent);
                float slopeU = (MorphOffset(normalize(direction + tangent * SMOKE_NORMAL_STEP), seed) - offset) / SMOKE_NORMAL_STEP;
                float slopeV = (MorphOffset(normalize(direction + bitangent * SMOKE_NORMAL_STEP), seed) - offset) / SMOKE_NORMAL_STEP;
                float3 lean = mul(turn, tangent * slopeU + bitangent * slopeV) / max(radius * 2.0, 1e-4);
                positionWS += normalWS * offset * radius;
                normalWS = normalize(normalWS - lean);
            }

            float bump = PuffNoise(direction);
            float3 tilt = mul(turn, BumpedNormal(direction, bump) - direction) / max(radius * 2.0, 1e-4) * _SmokeShape.y;
            positionWS += normalWS * bump * _SmokeNoise.x * radius;

            output.positionWS = positionWS;
            output.positionCS = TransformWorldToHClip(positionWS);
            output.normalWS = normalize(normalWS + tilt);
            output.directionLocal = direction;
            #if defined(UNITY_INSTANCING_ENABLED)
            output.puffFade = _PuffFades[unity_InstanceID];
            output.anime = float2(_PuffDissolves[unity_InstanceID], _PuffSweeps[unity_InstanceID]);
            #else
            output.puffFade = 1;
            output.anime = 0;
            #endif
            return output;
        }

        // Below 0 the pixel is gone: the anime dissolve when the profile has it on, else the dither or fade texture.
        float Survive(Varyings input, out float noise)
        {
            noise = 0;
            [branch] if (_SmokeAnime.x > 0.5)
                return AnimeSurvive(input.positionWS, normalize(input.normalWS), input.directionLocal, input.anime.x, noise);
            return FadeSurvive(input.positionCS, input.directionLocal, input.puffFade);
        }

        half4 Frag(Varyings input) : SV_Target
        {
            float noise;
            float survive = Survive(input, noise);
            clip(survive);
            half3 colour;
            [branch] if (_SmokeAnime.x > 0.5)
            {
                colour = AnimeTone(normalize(input.normalWS), noise, input.anime.y, survive, input.anime.x);
            }
            else
            {
                colour = SmokeTone(normalize(input.normalWS));
                colour = FadeRim(input.directionLocal, input.puffFade) ? _SmokeShadow.rgb : colour;
            }
            // _SmokeShape.z keeps the scene fog off (the sky clouds, far away); 0 for every smoke.
            colour = lerp(MixFog(colour, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z)), colour, _SmokeShape.z);
            return half4(colour, 1);
        }

        half4 FragDepth(Varyings input) : SV_Target
        {
            float noise;
            clip(Survive(input, noise));
            return 0;
        }

        half4 FragDepthNormals(Varyings input) : SV_Target
        {
            float noise;
            clip(Survive(input, noise));
            return half4(normalize(input.normalWS), _SmokeOutline);
        }
        ENDHLSL

        Pass
        {
            Name "SmokeSphere"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepthNormals
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
