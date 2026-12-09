#ifndef CRAB_FOG_TERRAIN_INCLUDED
#define CRAB_FOG_TERRAIN_INCLUDED

// Ground under a fog sample, from the heightmap FogHeightmap bakes:
// R height (0..1 of size.y), G slope in degrees.
// Shared by the ground fog shells and the volume fog. Include after Core.hlsl.
// origin: terrain world origin. size: xyz terrain size, w heightmap resolution.
// Returns x world height, y slope in degrees.
float2 FogTerrainSample(TEXTURE2D_PARAM(heightTex, heightSampler), float2 xz, float3 origin, float4 size)
{
    // Heightmap samples sit on texel corners, so map 0..1 onto texel centres.
    float res = size.w;
    float2 uv01 = saturate((xz - origin.xz) / max(size.xz, 1e-4));
    float2 uv = (uv01 * (res - 1.0) + 0.5) / res;
    float2 hs = SAMPLE_TEXTURE2D_LOD(heightTex, heightSampler, uv, 0).rg;
    return float2(origin.y + hs.x * size.y, hs.y);
}

float FogTerrainHeight(TEXTURE2D_PARAM(heightTex, heightSampler), float2 xz, float3 origin, float4 size)
{
    return FogTerrainSample(TEXTURE2D_ARGS(heightTex, heightSampler), xz, origin, size).x;
}

// 1 where fog may sit, 0 where it is masked off. Ground above maxHeight and ground
// steeper than maxSlope fade out over their fade bands. on: x height cap, y slope mask (0 or 1).
float FogTerrainMask(float2 ground, float maxHeight, float heightFade, float maxSlope, float slopeFade, float2 on)
{
    float heightMask = 1.0 - smoothstep(maxHeight - max(heightFade, 1e-3), maxHeight, ground.x);
    float slopeMask = 1.0 - smoothstep(maxSlope - max(slopeFade, 1e-3), maxSlope, ground.y);
    return lerp(1.0, heightMask, on.x) * lerp(1.0, slopeMask, on.y);
}

#endif
