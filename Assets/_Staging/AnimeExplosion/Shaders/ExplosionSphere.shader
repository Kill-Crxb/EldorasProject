// Anime explosion: one instanced sphere mesh per puff (AnimeExplosion draws them), pulled onto the smooth union of
// every puff at the joins exactly as Crab/SmokeSphere does, and bumped by the same spinning noise.
//
// Each puff's heat and fade come from _PuffLooks by instance. The main light cuts the merged normal into light, mid and
// shadow tones, from the fire palette or the smoke palette. Which palette is per pixel: smoke closes over the fire in
// patches of the carve texture as the heat falls (Crust), and the fire lasts longer inside pockets.
//
// The carve (Gregory Oliveira's trick): the carve texture, sampled by direction in the puff's own turned frame, is
// thresholded into pockets that take the next tone down. Each pocket gets a shadow where its rim stands between it and
// the light: the texture is sampled again a little towards the light along the surface (the light direction in the
// puff's tangent plane), and where that sample is outside the pocket the pixel takes the deep tone. Dissolving opens
// holes from the lowest noise up, i.e. from the pockets' middles, and the pockets ride the hole threshold, so the
// shadows follow the new shapes as the puff dies.
//
// The depth and depth-normals passes clip the same holes, so ToonOutlinePost draws edge lines round what is left.

Shader "Crab/ExplosionSphere"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "../../AnimeSmoke/Shaders/SmokeCommon.hlsl"

        #define EXPLOSION_MERGE_STEPS 2

        float4 _ExFireLight;
        float4 _ExFireMid;
        float4 _ExFireShadow;
        float4 _ExFireDeep;
        float4 _ExSmokeLight;
        float4 _ExSmokeMid;
        float4 _ExSmokeShadow;
        float4 _ExSmokeDeep;
        float4 _ExToon;        // light step, shadow step
        float4 _ExCarve;       // pocket depth, shadow shift in radii, crust breakup, pocket glow
        float4 _ExCarveScale;  // carve repeats per puff, crust repeats per puff, hole rim width
        float4 _PuffLooks[SMOKE_PUFF_SLOTS];  // heat, fade
        TEXTURE2D(_ExCarveTex);
        SAMPLER(sampler_ExCarveTex);

        struct Attributes
        {
            float4 positionOS : POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 directionLocal : TEXCOORD2;
            float3 lightLocal : TEXCOORD3;
            nointerpolation float2 look : TEXCOORD4;
        };

        // The carve texture over a puff, by direction in its own turned frame (triplanar, weights sharpened so the
        // three projections rarely mix), 0..1.
        float CarveNoise(float3 directionLocal, float scale, float shift)
        {
            float3 weight = pow(abs(directionLocal), 6.0);
            weight /= weight.x + weight.y + weight.z;
            float x = SAMPLE_TEXTURE2D(_ExCarveTex, sampler_ExCarveTex, directionLocal.yz * scale + 0.5 + shift).r;
            float y = SAMPLE_TEXTURE2D(_ExCarveTex, sampler_ExCarveTex, directionLocal.xz * scale + 0.17 + shift).r;
            float z = SAMPLE_TEXTURE2D(_ExCarveTex, sampler_ExCarveTex, directionLocal.xy * scale + 0.71 + shift).r;
            return x * weight.x + y * weight.y + z * weight.z;
        }

        // Tone 0 light, 1 mid, 2 shadow, 3 deep.
        half3 Tone(int tone, bool fire)
        {
            float4 colour = fire ? _ExFireDeep : _ExSmokeDeep;
            colour = tone == 2 ? (fire ? _ExFireShadow : _ExSmokeShadow) : colour;
            colour = tone == 1 ? (fire ? _ExFireMid : _ExSmokeMid) : colour;
            colour = tone == 0 ? (fire ? _ExFireLight : _ExSmokeLight) : colour;
            return half3(colour.rgb);
        }

        // Below 0 the pixel has dissolved. The +0.01 keeps a solid puff's lowest noise from clipping at fade 1.
        float Survive(float noise, float fade)
        {
            return noise * 0.98 + 0.01 - (1.0 - fade);
        }

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;

            #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED) || defined(UNITY_STEREO_INSTANCING_ENABLED)
            uint index = unity_InstanceID;
            #else
            uint index = 0;
            #endif

            // The rig's matrix is turn x (radius x 2), so dividing by twice the radius leaves the pure turn.
            float4x4 objectToWorld = GetObjectToWorldMatrix();
            float radius = length(objectToWorld._m00_m10_m20) * 0.5;
            float3x3 turn = (float3x3)objectToWorld / max(radius * 2.0, 1e-4);
            float3 centre = objectToWorld._m03_m13_m23;

            float3 direction = normalize(input.positionOS.xyz);
            float3 normalWS = normalize(mul(turn, direction));
            float3 positionWS = centre + normalWS * radius;
            [branch] if (_SmokeShape.x > 0)
            {
                float3 slope = normalWS;
                [unroll] for (int k = 0; k < EXPLOSION_MERGE_STEPS; k++)
                {
                    float gap = UnionDistance(positionWS, slope);
                    positionWS -= slope * gap;
                }
                UnionDistance(positionWS, slope);
                normalWS = slope;
            }

            positionWS += normalWS * PuffNoise(direction) * _SmokeNoise.x * radius;

            output.positionWS = positionWS;
            output.positionCS = TransformWorldToHClip(positionWS);
            output.normalWS = normalWS;
            output.directionLocal = direction;
            output.lightLocal = mul(transpose(turn), GetMainLight().direction);
            output.look = _PuffLooks[index].xy;
            return output;
        }

        half4 Frag(Varyings input) : SV_Target
        {
            float3 direction = normalize(input.directionLocal);
            float heat = input.look.x;
            float fade = input.look.y;

            float noise = CarveNoise(direction, _ExCarveScale.x, 0);
            float survive = Survive(noise, fade);
            clip(survive);

            // Pockets ride the hole threshold, plus a rim while dissolving.
            float rim = fade < 1.0 ? _ExCarveScale.z : 0.0;
            float pocketDepth = _ExCarve.x + rim;
            bool pocket = survive < pocketDepth;

            float3 light = normalize(input.lightLocal);
            float3 alongSurface = light - direction * dot(direction, light);
            float3 towardLight = normalize(direction + alongSurface * _ExCarve.y);
            bool shaded = pocket && Survive(CarveNoise(towardLight, _ExCarveScale.x, 0), fade) >= pocketDepth;

            float crust = lerp(0.5, CarveNoise(direction, _ExCarveScale.y, 0.37), _ExCarve.z);
            bool fire = crust < heat + (pocket ? _ExCarve.w * heat : 0.0);

            float facing = dot(normalize(input.normalWS), GetMainLight().direction);
            int tone = facing > _ExToon.x ? 0 : (facing > _ExToon.y ? 1 : 2);
            tone = pocket ? min(tone + 1, 2) : tone;
            tone = shaded ? 3 : tone;

            half3 colour = Tone(tone, fire);
            colour = MixFog(colour, ComputeFogFactor(TransformWorldToHClip(input.positionWS).z));
            return half4(colour, 1);
        }

        half4 FragDepth(Varyings input) : SV_Target
        {
            clip(Survive(CarveNoise(normalize(input.directionLocal), _ExCarveScale.x, 0), input.look.y));
            return 0;
        }

        half4 FragDepthNormals(Varyings input) : SV_Target
        {
            clip(Survive(CarveNoise(normalize(input.directionLocal), _ExCarveScale.x, 0), input.look.y));
            return half4(normalize(input.normalWS), _SmokeOutline);
        }
        ENDHLSL

        Pass
        {
            Name "ExplosionSphere"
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
