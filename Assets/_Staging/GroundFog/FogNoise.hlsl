#ifndef CRAB_FOG_NOISE_INCLUDED
#define CRAB_FOG_NOISE_INCLUDED

// Ground fog density noise, shared by the fog's density pass and the
// displacement map, so fog rolling in can fill the stir it left with the same
// pattern the player sees. Domain-warped value-noise fbm in world XZ, scrolled
// by wind. This is the slot a Stable Fluids sim replaces later.

float FogHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float FogValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = FogHash21(i);
    float b = FogHash21(i + float2(1, 0));
    float c = FogHash21(i + float2(0, 1));
    float d = FogHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float FogFbm(float2 p)
{
    float sum = 0.0;
    float amp = 0.5;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        sum += amp * FogValueNoise(p);
        p = p * 2.03 + 11.7;
        amp *= 0.5;
    }
    return sum / 0.9375;
}

// Interleaved gradient noise: a per-pixel jitter for hiding the steps between shells.
float FogIGN(float2 pixel)
{
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

// The warp drifts slower than the body, so billows roll and change shape
// instead of sliding across the ground as one sheet.
float FogDensityAt(float2 xz, float time, float noiseScale, float warp, float2 wind)
{
    float2 drift = wind * time;
    float2 q = (xz - drift * 0.6) * noiseScale * 0.5;
    float2 bend = float2(FogFbm(q), FogFbm(q + 17.3)) - 0.5;
    float2 p = (xz - drift) * noiseScale;
    return FogFbm(p + bend * warp);
}

#endif
