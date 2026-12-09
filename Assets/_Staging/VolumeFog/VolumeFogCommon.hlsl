#ifndef CRAB_VOLUME_FOG_COMMON_INCLUDED
#define CRAB_VOLUME_FOG_COMMON_INCLUDED

// The fullscreen plumbing shared by every shader VolumeFogFeature drives (Crab/VolumeFog,
// Crab/GroundFogVolume): the march's vertex, and the depth-aware smoothing and upsample that
// read the march as _BlitTexture. The feature expects pass 0 march, 1 composite, 2 blur H,
// 3 blur V. Include after Core.hlsl; the shader declares _BlurRadius and _DepthAware as
// material properties.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

float _BlurRadius;
float _DepthAware;
float4 _VFogMarchSize;   // xy march size, zw 1 / size, set by VolumeFogFeature

struct FullscreenVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
};

FullscreenVaryings FullscreenVert(uint vertexID : SV_VertexID)
{
    FullscreenVaryings o;
    o.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
    o.uv = GetFullScreenTriangleTexCoord(vertexID);
    return o;
}

// How far a march texel's depth agrees with this pixel's, so fog doesn't bleed across
// silhouettes when it is smoothed or upsampled.
float DepthMatch(float2 tapUV, float centreEye)
{
    float tapEye = LinearEyeDepth(SampleSceneDepth(tapUV), _ZBufferParams);
    return 1.0 / (abs(tapEye - centreEye) / centreEye * _DepthAware + 1e-3);
}

// One axis of a 5-tap Gaussian over the march (_BlitTexture), weighted by depth match.
float4 BlurFog(float2 uv, float2 axis)
{
    float centreEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
    float2 stepUV = axis * _BlurRadius * _VFogMarchSize.zw;
    float4 sum = 0.0;
    float weightSum = 0.0;

    [unroll]
    for (int k = -2; k <= 2; k++)
    {
        float2 tapUV = uv + stepUV * k;
        float w = exp(-0.5 * k * k) * DepthMatch(tapUV, centreEye) + 1e-6;
        sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, tapUV, 0) * w;
        weightSum += w;
    }
    return sum / weightSum;
}

// Four nearest march texels, bilinear weights scaled down where a texel's depth
// differs from this pixel's, so fog doesn't bleed across silhouettes. The march
// sampled depth at its texel centres, so the same uvs read the same depths here.
float4 UpsampleFog(float2 uv)
{
    float2 texel = uv * _VFogMarchSize.xy - 0.5;
    float2 base = floor(texel);
    float2 f = texel - base;
    float centreEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
    float4 sum = 0.0;
    float weightSum = 0.0;

    [unroll]
    for (int k = 0; k < 4; k++)
    {
        float2 o = float2(k & 1, k >> 1);
        float2 tapUV = (base + o + 0.5) * _VFogMarchSize.zw;
        float2 bilinear = lerp(1.0 - f, f, o);
        float w = bilinear.x * bilinear.y * DepthMatch(tapUV, centreEye) + 1e-6;
        sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tapUV, 0) * w;
        weightSum += w;
    }
    return sum / weightSum;
}

// The world-space view ray through this pixel and the distance to the scene along it.
// The depth texture is 0..1 everywhere, but on OpenGL clip space z runs -1..1, so it is
// remapped before reconstructing the position (URP's own recipe); without it, on GL every
// surface came out about twice as far away and fog behind it was painted onto it.
void SceneRay(float2 uv, out float3 rd, out float sceneDist)
{
    float rawDepth = SampleSceneDepth(uv);
    #if !UNITY_REVERSED_Z
        rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
    #endif
    float3 toScene = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
    sceneDist = length(toScene);
    rd = toScene / max(sceneDist, 1e-4);
}

// Where a ray is between two heights: (enter, exit) distances along it.
float2 RaySlab(float originY, float dirY, float yMin, float yMax)
{
    float safeY = abs(dirY) < 1e-5 ? 1e-5 : dirY;
    float t0 = (yMin - originY) / safeY;
    float t1 = (yMax - originY) / safeY;
    return float2(min(t0, t1), max(t0, t1));
}

#endif
