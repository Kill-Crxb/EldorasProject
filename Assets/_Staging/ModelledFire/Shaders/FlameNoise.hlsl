#ifndef CRAB_FLAME_NOISE_INCLUDED
#define CRAB_FLAME_NOISE_INCLUDED

// Two-octave value noise in -1..1 for licking flame edges. Cheap and texture-free; smooth enough that the hard
// tone cuts stay clean.

float FlameHash3(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float FlameValueNoise(float3 p)
{
    float3 cell = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float x00 = lerp(FlameHash3(cell), FlameHash3(cell + float3(1, 0, 0)), f.x);
    float x10 = lerp(FlameHash3(cell + float3(0, 1, 0)), FlameHash3(cell + float3(1, 1, 0)), f.x);
    float x01 = lerp(FlameHash3(cell + float3(0, 0, 1)), FlameHash3(cell + float3(1, 0, 1)), f.x);
    float x11 = lerp(FlameHash3(cell + float3(0, 1, 1)), FlameHash3(cell + float3(1, 1, 1)), f.x);
    return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
}

float FlameNoise(float3 p)
{
    float n = FlameValueNoise(p) * 0.65 + FlameValueNoise(p * 2.13 + 17.1) * 0.35;
    return n * 2.0 - 1.0;
}

#endif
