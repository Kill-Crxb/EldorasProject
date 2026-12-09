// Facet shading for Crab/Gem. One pass, used by both materials: _BackFace 1 shades the far wall
// (normal flipped to face the eye, darker tones), 0 the near facets (rim, see-through).
// Expects the shader's HLSLINCLUDE (material constants, CrabGemCommon.hlsl) above it.

#ifndef CRAB_GEM_PASS_INCLUDED
#define CRAB_GEM_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalOS   : TEXCOORD1;
    half3  deep       : TEXCOORD2;
    half3  mid        : TEXCOORD3;
    half3  light      : TEXCOORD4;
    half   fog        : TEXCOORD5;
};

Varyings GemVertex(Attributes IN)
{
    Varyings OUT = (Varyings)0;
    GemValue gem = ReadGem();

    OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
    OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
    OUT.normalOS = IN.normalOS;

    // The seed is the same for the whole renderer, so the colour shift is done per vertex.
    OUT.deep = JitterColour(_DeepColor.rgb, gem.seed, _HueJitter, _SatJitter, _ValJitter);
    OUT.mid = JitterColour(_MidColor.rgb, gem.seed, _HueJitter, _SatJitter, _ValJitter);
    OUT.light = JitterColour(_LightColor.rgb, gem.seed, _HueJitter, _SatJitter, _ValJitter);
    OUT.fog = ComputeFogFactor(OUT.positionCS.z);
    return OUT;
}

half3 ToneColour(Varyings IN, half tone)
{
    half3 low = lerp(IN.deep, IN.mid, saturate(tone * 2.0));
    return lerp(low, IN.light, saturate(tone * 2.0 - 1.0));
}

half4 GemFragment(Varyings IN) : SV_Target
{
    GemValue gem = ReadGem();
    uint seed = gem.seed;
    half front = 1.0 - _BackFace;

    // Back faces point away from the eye; flip them so they shade as the inside of the far wall.
    float3 meshNormalOS = normalize(IN.normalOS);
    float3 normalWS = normalize(TransformObjectToWorldNormal(meshNormalOS * (1.0 - 2.0 * _BackFace)));
    float3 viewWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
    float3 viewOS = normalize(TransformWorldToObjectDir(viewWS));

    // One flat tone per facet, slid by the view along a seeded axis. Back facets sit lower on the ramp.
    int3 facetId = (int3)round(meshNormalOS * 32.0);
    half facetPick = GemRand3(seed, facetId);
    half slide = dot(viewOS, normalize(SeededVector(seed, SLOT_SHIMMER) + 1e-4)) * _Shimmer;
    half band = floor(frac(facetPick + slide) * _FacetTones) / max(_FacetTones - 1.0, 1.0);
    half facing = saturate(dot(normalWS, viewWS));
    half tone = saturate(band + _ToneBias * 0.5 + step(0.9, facing) * _FacingBoost);
    tone *= lerp(1.0, _BackTone, _BackFace);
    half3 colour = ToneColour(IN, tone);
    half alpha = _Opacity;

    // Toon light, kept gentle: a gem is mostly its own colour.
    float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
    Light mainLight = GetMainLight(shadowCoord);
    half ndotl = dot(normalWS, mainLight.direction);
    half lit = smoothstep(_Terminator - _TerminatorSoftness, _Terminator + _TerminatorSoftness, ndotl);
    lit *= step(0.5, mainLight.shadowAttenuation);
    half3 shade = lerp(half3(1, 1, 1), _ShadeColor.rgb, _ShadeStrength);
    colour *= lerp(shade, half3(1, 1, 1), lit);

    // Rim (front only): facets turning away pick up the light tone and close up.
    half rim = step(1.0 - _RimWidth, 1.0 - facing) * front;
    colour = lerp(colour, IN.light, rim * _RimStrength);
    alpha = lerp(alpha, 1.0, rim * _RimStrength);

    // Glint: a whole facet flashes when it mirrors the light into the eye. Inner glints read as fire.
    float3 mirror = reflect(-viewWS, normalWS);
    half glint = step(1.0 - _GlintSize, dot(mirror, mainLight.direction)) * lit;
    colour = lerp(colour, _GlintColor.rgb, glint);
    alpha = max(alpha, glint);

    // Sparkle: a few facets twinkle. Cloudy stones sparkle less.
    half sparklePick = GemRand3(seed ^ GemHash(SLOT_SPARKLE), facetId);
    half twinkle = pow(saturate(sin(_Time.y * _SparkleSpeed + sparklePick * 40.0)), 24.0);
    half sparkle = twinkle * step(sparklePick, _SparkleAmount) * (1.0 - gem.cloud);
    colour += _SparkleColor.rgb * sparkle;
    alpha = max(alpha, saturate(sparkle));

    colour = MixFog(colour, IN.fog);
    return half4(colour, alpha);
}

#endif
