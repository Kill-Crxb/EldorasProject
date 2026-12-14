#ifndef CRAB_FLAME_DENSITY_INCLUDED
#define CRAB_FLAME_DENSITY_INCLUDED

// The density field of a modelled flame: soft circles summed (erasers weigh negative). FlameBlob and EraserBlob
// mirror FlameRig.Flame / Eraser in C# line for line; change one, change the other.

#define FLAME_BLOB_SLOTS 128
#define FLAME_MAX_FLAMES 48
#define FLAME_MAX_ERASERS 16
#define FLAME_TWO_PI 6.28318530718

float4 _FlameA;   // procedural flame count, lifetime, base height, rise speed
float4 _FlameB;   // start radius min, max, end radius, spread
float4 _FlameC;   // sway, sway frequency, erase strength, aspect
float4 _EraserA;  // procedural eraser count, lifetime, height, jitter
float4 _EraserB;  // rise, side, drift, radius
float4 _Blobs[FLAME_BLOB_SLOTS];
float4 _BlobAxes[FLAME_BLOB_SLOTS];  // volume takes: unit travel direction, stretch (1 = round)
float _BlobCount;
float _TimeOffset;
float4 _CoreColor;
float4 _BodyColor;
float4 _RimColor;
float4 _Steps;     // core, body, rim, top fade
float _PixelCells;
float4 _Glow;      // extra brightness on core, body (0 = flat); HDR above 1 feeds bloom

// The three flat tones and the hard edge. Clips below the rim.
half4 FlameTone(float density)
{
    clip(density - _Steps.z);
    float3 colour = _RimColor.rgb;
    colour = lerp(colour, _BodyColor.rgb * (1.0 + _Glow.y), step(_Steps.y, density));
    colour = lerp(colour, _CoreColor.rgb * (1.0 + _Glow.x), step(_Steps.x, density));
    return half4(colour, 1);
}

float FlameHash01(uint n)
{
    n = (n ^ 61u) ^ (n >> 16);
    n *= 9u;
    n ^= n >> 4;
    n *= 0x27d4eb2du;
    n ^= n >> 15;
    return n * (1.0 / 4294967296.0);
}

float4 FlameBlob(float age, uint seed)
{
    float t = age / _FlameA.y;
    float h0 = FlameHash01(seed * 3u);
    float h1 = FlameHash01(seed * 3u + 1u);
    float h2 = FlameHash01(seed * 3u + 2u);
    float x = 0.5 + (h0 - 0.5) * 2.0 * _FlameB.w + sin(h2 * FLAME_TWO_PI + age * _FlameC.y * FLAME_TWO_PI) * _FlameC.x * t;
    float y = _FlameA.z + age * _FlameA.w;
    float r = lerp(lerp(_FlameB.x, _FlameB.y, h1), _FlameB.z, t);
    return float4(x, y, r, 1.0);
}

float4 EraserBlob(float age, uint seed)
{
    float t = age / _EraserA.y;
    float side = FlameHash01(seed * 3u) < 0.5 ? -1.0 : 1.0;
    float x = 0.5 + side * (_EraserB.y - _EraserB.z * t);
    float y = _EraserA.z + FlameHash01(seed * 3u + 1u) * _EraserA.w + age * _EraserB.x;
    float r = _EraserB.w * sin(PI * t);
    return float4(x, y, r, -_FlameC.z);
}

// Circles keep round on a non-square quad: across distances are scaled by the aspect so radii are in heights.
float BlobField(float2 uv, float4 blob)
{
    float2 d = uv - blob.xy;
    d.x *= _FlameC.w;
    float q = saturate(1.0 - dot(d, d) / max(blob.z * blob.z, 1e-5));
    return q * q * blob.w;
}

float ListedDensity(float2 uv)
{
    float density = 0;
    int count = (int)_BlobCount;
    [loop] for (int i = 0; i < count; i++)
        density += BlobField(uv, _Blobs[i]);
    return density;
}

// Each slot cycles once per lifetime from its own phase; the cycle number reseeds it, so no two lives match.
float ProceduralDensity(float2 uv, float time)
{
    float density = 0;
    int flames = min((int)_FlameA.x, FLAME_MAX_FLAMES);
    [loop] for (int i = 0; i < flames; i++)
    {
        float cycle = time / _FlameA.y + FlameHash01(i * 7u + 1u);
        density += BlobField(uv, FlameBlob(frac(cycle) * _FlameA.y, (uint)floor(cycle) * 977u + i));
    }

    int erasers = min((int)_EraserA.x, FLAME_MAX_ERASERS);
    [loop] for (int j = 0; j < erasers; j++)
    {
        float cycle = time / _EraserA.y + FlameHash01(j * 13u + 5u);
        density += BlobField(uv, EraserBlob(frac(cycle) * _EraserA.y, (uint)floor(cycle) * 641u + j + 100000u));
    }

    return density;
}

// Volume takes: each blob is a world ellipsoid (centre, radius; negative radius for an eraser), stretched along its
// travel by _BlobAxes. Space is squashed along the axis so the ellipsoid becomes a sphere, then the ray's closest
// approach gives the same soft circle from every side, so the merged shape has depth without marching.
// Returns (density, distance along the ray to the flame's front). The front is the entry points of the flame
// spheres the ray passes through, weighted by how much each adds, so the fire writes a real per-pixel depth and
// walls cut it where they meet it.
float2 ProjectedDensity(float3 rayOrigin, float3 rayDirection)
{
    float density = 0;
    float frontSum = 0;
    float frontWeight = 0;
    int count = (int)_BlobCount;
    [loop] for (int i = 0; i < count; i++)
    {
        float4 blob = _Blobs[i];
        float4 axis = _BlobAxes[i];
        float squash = 1.0 / max(axis.w, 1.0) - 1.0;
        float3 toCentre = blob.xyz - rayOrigin;
        toCentre += axis.xyz * dot(toCentre, axis.xyz) * squash;
        float3 direction = rayDirection + axis.xyz * dot(rayDirection, axis.xyz) * squash;
        float stepSquared = max(dot(direction, direction), 1e-5);
        float reach = dot(toCentre, direction);
        float along = reach / stepSquared;
        float miss = dot(toCentre, toCentre) - along * reach;
        float radius = abs(blob.w);
        float q = saturate(1.0 - miss / max(radius * radius, 1e-5));
        float ahead = along > 0 ? 1.0 : 0.0;
        float add = q * q * ahead;
        density += add * (blob.w > 0 ? 1.0 : -_FlameC.z);

        float entry = along - sqrt(max(radius * radius - miss, 0) / stepSquared);
        float front = blob.w > 0 ? add : 0;
        frontSum += max(entry, 0) * front;
        frontWeight += front;
    }
    return float2(density, frontSum / max(frontWeight, 1e-5));
}

#endif
