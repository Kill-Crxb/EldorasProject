// Shared by Crab/Gem, Crab/GemInterior, Crab/GemStylised and Crab/MetalStylised: the seed hashes and the per-renderer value GemLook packs.
//
// Renderer Shader User Value (Unity 6.3+, unity_RendererUserValue):
//   bits 0-23  seed        → hue shift, facet tones, cloud placement, sparkle phase
//   bits 24-27 cloudiness  → 0 clear .. 15 milky
//   bits 28-29 cracks      → 0..3
// The gem and its inside children carry the same value, so they agree on everything.

#ifndef CRAB_GEM_COMMON_INCLUDED
#define CRAB_GEM_COMMON_INCLUDED

// PCG hash: one uint in, a well-mixed uint out. Slots let one seed feed many values.
uint GemHash(uint v)
{
    uint state = v * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}

float GemRand(uint seed, uint slot)
{
    return GemHash(seed ^ GemHash(slot + 1u)) / 4294967295.0;
}

float GemRand3(uint seed, int3 cell)
{
    uint h = GemHash(seed ^ GemHash(asuint(cell.x) ^ GemHash(asuint(cell.y) ^ GemHash(asuint(cell.z)))));
    return h / 4294967295.0;
}

float3 SeededVector(uint seed, uint slot)
{
    return float3(GemRand(seed, slot), GemRand(seed, slot + 1u), GemRand(seed, slot + 2u)) * 2.0 - 1.0;
}

// Seed slots. Adding a slot never changes the existing ones.
#define SLOT_HUE     0u
#define SLOT_SAT     1u
#define SLOT_VAL     2u
#define SLOT_SHIMMER 3u
#define SLOT_CLOUD   6u
#define SLOT_CRACK   10u
#define SLOT_SPARKLE 30u
#define SLOT_STRIPE  40u  // Crab/MetalStylised: stripe shift
#define SLOT_PATTERN 41u  // Crab/MetalStylised: pattern offset (SeededVector, 41-43)
#define SLOT_EDGE    44u  // Crab/MetalStylised: edge grind wave offset
#define SLOT_CONSTELLATION 50u  // Crab/GemStylised: constellation plane (50-52), walk (53-55), stars (60 on, 3 each)

struct GemValue
{
    uint seed;
    half cloud;
    uint cracks;
};

// A renderer with no value (no GemLook) uses the material's preview numbers.
GemValue ReadGemValue(float previewSeed, half previewCloud, half previewCracks)
{
    GemValue gem;
    uint packed = unity_RendererUserValue;
    gem.seed = packed & 0xFFFFFFu;
    gem.cloud = ((packed >> 24) & 15u) / 15.0;
    gem.cracks = (packed >> 28) & 3u;

    if (packed == 0u)
    {
        gem.seed = (uint)previewSeed;
        gem.cloud = previewCloud / 15.0;
        gem.cracks = (uint)previewCracks;
    }
    return gem;
}

half3 JitterColour(half3 colour, uint seed, half hueJitter, half satJitter, half valJitter)
{
    half3 hsv = RgbToHsv(colour);
    hsv.x = frac(hsv.x + (GemRand(seed, SLOT_HUE) - 0.5) * hueJitter / 180.0);
    hsv.y = saturate(hsv.y * (1.0 + (GemRand(seed, SLOT_SAT) - 0.5) * 2.0 * satJitter));
    hsv.z = hsv.z * (1.0 + (GemRand(seed, SLOT_VAL) - 0.5) * 2.0 * valJitter);
    return HsvToRgb(hsv);
}

#endif
