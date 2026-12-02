#ifndef CRAB_PORTAL_COMMON_INCLUDED
#define CRAB_PORTAL_COMMON_INCLUDED

// Shared by the portal shaders. The globals are set per draw by
// PortalCloudRenderer through one property block, so the cloud shells and the
// rings open, swirl and seed together.

float4x4 _PortalToWorld;
float _PortalPhase;     // 0 closed .. 1 open, already eased
float _PortalTime;      // swirl time, sped up while opening
float4 _PortalSeed;     // xy noise offset so two portals don't swirl in step

// Steps t into equal bands; bands below 0.5 leave it smooth.
float PortalPosterise(float t, float bands)
{
    float b = max(bands, 1.0);
    return lerp(t, floor(t * b + 0.5) / b, step(0.5, bands));
}

// Three stops: a at 0, b at split, c at 1.
half3 PortalGradient(float t, half3 a, half3 b, half3 c, float split)
{
    half3 low = lerp(a, b, saturate(t / max(split, 1e-3)));
    return lerp(low, c, saturate((t - split) / max(1.0 - split, 1e-3)));
}

float2 PortalRotate(float2 p, float turns)
{
    float s = sin(turns * TWO_PI);
    float c = cos(turns * TWO_PI);
    return float2(p.x * c - p.y * s, p.x * s + p.y * c);
}

#endif
