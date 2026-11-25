#ifndef CRAB_DISPLACEMENT_INCLUDED
#define CRAB_DISPLACEMENT_INCLUDED

// Character displacement field, pushed as globals by DisplacementMap.
// R grass trample, G fog stir (both 0..1), BA push direction in xz.
// Globals, not UnityPerMaterial: in there they would break the SRP Batcher.
// _CrabDisplacementArea.w is 0 when no map is running, so every read is off.
// Include after Core.hlsl.

TEXTURE2D(_CrabDisplacementTex);
float4 _CrabDisplacementArea;   // xy centre xz, z 1 / map width (m), w on

float4 SampleDisplacement(float2 xz)
{
    float2 uv = (xz - _CrabDisplacementArea.xy) * _CrabDisplacementArea.z + 0.5;
    float2 edge = abs(uv - 0.5) * 2.0;
    float on = _CrabDisplacementArea.w * (1.0 - smoothstep(0.8, 1.0, max(edge.x, edge.y)));
    float4 d = SAMPLE_TEXTURE2D_LOD(_CrabDisplacementTex, sampler_LinearClamp, uv, 0);
    return float4(d.rg * on, d.ba);
}

#endif
