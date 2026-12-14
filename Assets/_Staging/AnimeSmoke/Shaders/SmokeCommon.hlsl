#ifndef CRAB_SMOKE_COMMON_INCLUDED
#define CRAB_SMOKE_COMMON_INCLUDED

// Shared by the anime smoke shaders: the flat toon tones from the main light, the spinning puff noise, and the box
// march helpers for the grid takes. Values come from SmokeProfile.Write; the noise is the fire's FlameNoise.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "../../ModelledFire/Shaders/FlameNoise.hlsl"
#include "../../AnimeTiming/Shaders/VfxClock.hlsl"

#define SMOKE_NORMAL_STEP 0.05
#define SMOKE_PUFF_SLOTS 64

float4 _SmokeLight;
float4 _SmokeMid;
float4 _SmokeShadow;
float4 _SmokeFogColor;
float4 _SmokeToon;    // light step, shadow step, edge density, erosion
float4 _SmokeNoise;   // amount in radii, cells per puff, churn per second, erosion cells per metre
float4 _SmokeFog;     // density per metre, bands, opacity, march steps
float _SmokeOutline;  // DepthNormals alpha: 0 takes edge lines, 1 is ToonOutlinePost's no-line ID
float4 _SmokeShape;   // merge blend width in metres, noise shading tilt, scene fog kept off (sky clouds)
float _SmokeFade;     // opacity, 1 = solid; a dying deployed smoke eases it to 0
float4 _SmokeFadeNoise;  // texture on (1) or dither (0), repeats per puff, shadow rim width
TEXTURE2D(_SmokeFadeTex);
SAMPLER(sampler_SmokeFadeTex);

float4 _SmokeAnime;      // anime dissolve on (1), noise weight, edge band width, shadow sweep depth (tone units)
float4 _SmokeEdgeColor;
float4 _SmokeMorph;      // lump amount in radii, lump cells per puff, speed, squash-stretch share

float4 _Puffs[SMOKE_PUFF_SLOTS];      // centre, radius
float4 _PuffSpins[SMOKE_PUFF_SLOTS];  // turn axis, angle in radians
float _PuffFades[SMOKE_PUFF_SLOTS];   // each puff's own fade, 1 = solid; the pillar chain's links dissolve on their own
float _PuffDissolves[SMOKE_PUFF_SLOTS]; // anime dissolve: each puff's dissolve, 0 = whole, 1 = gone
float _PuffSweeps[SMOKE_PUFF_SLOTS];    // anime dissolve: share of noise cells pushed into a shadow pocket
float _PuffCount;

half3 SmokeTone(float3 normalWS)
{
    float facing = dot(normalWS, GetMainLight().direction);
    float3 colour = _SmokeShadow.rgb;
    colour = lerp(colour, _SmokeMid.rgb, step(_SmokeToon.y, facing));
    colour = lerp(colour, _SmokeLight.rgb, step(_SmokeToon.x, facing));
    return half3(colour);
}

// Screen-door transparency for the solid puffs: a 4x4 ordered dither drops pixels as the fade falls, so the puffs
// thin out evenly and still write depth (and edge lines) where they remain. FadeSurvive swaps in the fade texture.
static const float SmokeBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

// The fade texture over a puff, by direction in its own turned frame (triplanar, weights sharpened so the three
// projections rarely mix), 0..1. Turns with the puff like the surface noise.
float PuffFadeNoise(float3 directionLocal)
{
    float3 weight = pow(abs(directionLocal), 6.0);
    weight /= weight.x + weight.y + weight.z;
    float2 scale = _SmokeFadeNoise.yy;
    float x = SAMPLE_TEXTURE2D(_SmokeFadeTex, sampler_SmokeFadeTex, directionLocal.yz * scale + 0.5).r;
    float y = SAMPLE_TEXTURE2D(_SmokeFadeTex, sampler_SmokeFadeTex, directionLocal.xz * scale + 0.17).r;
    float z = SAMPLE_TEXTURE2D(_SmokeFadeTex, sampler_SmokeFadeTex, directionLocal.xy * scale + 0.71).r;
    return x * weight.x + y * weight.y + z * weight.z;
}

// How far a point is inside the dying cloud: below 0 it is gone. The dither when there is no fade texture; with
// one, holes open along the cellular noise's ridges first and grow as the fade falls, so a puff breaks into
// smaller flat blobs that shrink away.
//
// A puff's own fade (a dissolving chain link) dies both ways at once: broken up by the texture and thinned by the
// dither together. Without a texture it only thins.
float FadeSurvive(float4 positionCS, float3 directionLocal, float puffFade)
{
    uint2 cell = (uint2)positionCS.xy & 3u;
    float dither = (SmokeBayer[cell.y * 4 + cell.x] + 0.5) / 16.0;
    [branch] if (_SmokeFadeNoise.x < 0.5) return min(_SmokeFade, puffFade) - dither;

    float noise = (1.0 - PuffFadeNoise(directionLocal)) * 0.98 + 0.01;
    float cloud = noise - (1.0 - _SmokeFade);
    float link = min(noise - (1.0 - puffFade), puffFade - dither);
    return min(cloud, link);
}

// The shadow-tone rim round the fade texture's holes, while either fade is falling.
bool FadeRim(float3 directionLocal, float puffFade)
{
    float fade = min(_SmokeFade, puffFade);
    if (_SmokeFadeNoise.x < 0.5 || fade >= 1.0) return false;
    float noise = (1.0 - PuffFadeNoise(directionLocal)) * 0.98 + 0.01;
    return noise - (1.0 - fade) < _SmokeFadeNoise.z;
}

// The anime dissolve (the explosions' Crab/ElementFX smoke balls, on a lit 3D puff). The map mixes the fade texture's
// cells with how squarely the surface faces the camera, so a puff is eaten through its cells and from its silhouette
// in, shrinking with a crisp edge; the dissolve is stretched by the edge width so the band is gone at 1.
// Returns how far the point survives (below 0 it is gone); noise is the cell value for the shadow sweep.
float AnimeSurvive(float3 positionWS, float3 normalWS, float3 directionLocal, float dissolve, out float noise)
{
    noise = PuffFadeNoise(directionLocal);
    float3 view = normalize(GetCameraPositionWS() - positionWS);
    float value = saturate(dot(normalWS, view));
    float map = lerp(value, noise, _SmokeAnime.y);
    return map - dissolve * (1.0 + _SmokeAnime.z);
}

// The three tones with the anime extras: the shadow pockets (noise cells under the sweep drop a tone, measured as
// half-Lambert tone units like ElementFX, so 0.5 = one full band), then the light edge band round the dissolve.
half3 AnimeTone(float3 normalWS, float noise, float sweep, float survive, float dissolve)
{
    float facing = dot(normalWS, GetMainLight().direction);
    facing -= step(noise, sweep) * step(0.001, sweep) * _SmokeAnime.w * 2.0;
    float3 colour = _SmokeShadow.rgb;
    colour = lerp(colour, _SmokeMid.rgb, step(_SmokeToon.y, facing));
    colour = lerp(colour, _SmokeLight.rgb, step(_SmokeToon.x, facing));
    bool edge = dissolve > 0.0 && survive < _SmokeAnime.z;
    return half3(edge ? _SmokeEdgeColor.rgb : colour);
}

// The morph: how far a puff's surface is pushed out (in radii) along a direction in its own turned frame. Broad, slow
// lumps from the flame noise, plus a squash and stretch along the frame's y axis (the second Legendre lobe, so the
// volume roughly holds: longer along y, thinner round the middle). Seed keeps each puff on its own phase.
float MorphOffset(float3 directionLocal, float seed)
{
    float t = VfxTime() * _SmokeMorph.z;
    float lumps = FlameNoise(directionLocal * _SmokeMorph.y + float3(seed * 17.0, t, seed * 5.0)) * _SmokeMorph.x;
    float breathe = sin((t + seed) * 6.2831853);
    float stretch = _SmokeMorph.w * breathe * (directionLocal.y * directionLocal.y * 1.5 - 0.5);
    return lumps + stretch;
}

// Rodrigues turn of a vector about a unit axis (xyz) by an angle in radians (w).
float3 SpinVector(float3 v, float4 spin)
{
    float s;
    float c;
    sincos(spin.w, s, c);
    return v * c + cross(spin.xyz, v) * s + spin.xyz * dot(spin.xyz, v) * (1.0 - c);
}

// Noise over a puff's surface, by direction from its centre in the puff's own turned frame, -1..1.
float PuffNoise(float3 directionLocal)
{
    return FlameNoise(directionLocal * _SmokeNoise.y + float3(0, VfxTime() * _SmokeNoise.z, 0));
}

// World noise eaten out of the projected and 3D clouds' density, 0..erosion. Climbs slowly with the smoke.
float Erosion(float3 positionWS)
{
    float3 drift = float3(0, VfxTime() * _SmokeNoise.z, 0);
    return (FlameNoise((positionWS - drift) * _SmokeNoise.w) * 0.5 + 0.5) * _SmokeToon.w;
}

// Signed distance to the union of every puff, and its outward slope, with a polynomial smooth-min of blend width
// _SmokeShape.x folded over the puffs. Unlike an exponential blend it only changes the surface where two puffs come
// within the blend width of each other, so the joins round off and every other part stays the puff's own sphere.
float UnionDistance(float3 positionWS, out float3 gradient)
{
    int count = (int)_PuffCount;
    float blend = max(_SmokeShape.x, 1e-4);
    float3 offset = positionWS - _Puffs[0].xyz;
    float gap = length(offset);
    float merged = gap - _Puffs[0].w;
    gradient = offset / max(gap, 1e-4);

    [loop] for (int i = 1; i < count; i++)
    {
        offset = positionWS - _Puffs[i].xyz;
        gap = length(offset);
        float puffDistance = gap - _Puffs[i].w;
        float take = saturate(0.5 + 0.5 * (merged - puffDistance) / blend);
        merged = lerp(merged, puffDistance, take) - blend * take * (1.0 - take);
        gradient = lerp(gradient, offset / max(gap, 1e-4), take);
    }

    gradient = normalize(gradient + float3(0, 1e-5, 0));
    return merged;
}

// The grid takes: the puffs splatted into a world-aligned box by FireVolume.compute, minus the erosion.
TEXTURE3D(_Density);
SAMPLER(sampler_Density);
float4 _BoundsMin;
float4 _BoundsMax;

float GridDensity(float3 positionWS)
{
    float3 uvw = (positionWS - _BoundsMin.xyz) / (_BoundsMax.xyz - _BoundsMin.xyz);
    return SAMPLE_TEXTURE3D_LOD(_Density, sampler_Density, uvw, 0).r - Erosion(positionWS);
}

// Where a ray is inside an axis-aligned box: (enter, leave) distances, enter clamped to the camera.
float2 BoxSpan(float3 origin, float3 direction, float3 boxMin, float3 boxMax)
{
    float3 reciprocal = 1.0 / direction;
    float3 t0 = (boxMin - origin) * reciprocal;
    float3 t1 = (boxMax - origin) * reciprocal;
    float3 nearSide = min(t0, t1);
    float3 farSide = max(t0, t1);
    float enter = max(max(max(nearSide.x, nearSide.y), nearSide.z), 0);
    float leave = min(min(farSide.x, farSide.y), farSide.z);
    return float2(enter, leave);
}

// Clip-space depth of a point along the view ray, for SV_Depth.
float RayDepth(float3 origin, float3 direction, float along)
{
    float4 pointCS = TransformWorldToHClip(origin + direction * along);
    float depth = pointCS.z / pointCS.w;
    #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
    depth = depth * 0.5 + 0.5;
    #endif
    return depth;
}

#endif
