// Manga screentone passes, driven by MangaFilterFeature. Do not assign to a material.
// 0 filter (replaces the colour), 1 overlay (multiplies over the colour).
// Lit areas are flat grey sheets between paper and ink. Below the shadow point the frame
// switches to dots, hatching and cross-hatching; dots invert past 50% so deep shadow reads
// as white dots on black, the way printed tone sheets do.

Shader "Hidden/NinjaGame/MangaFilter"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    float  _MangaStrength;
    float4 _MangaPaper;
    float4 _MangaInk;
    float4 _MangaBands;   // x black point, y white point, z tone steps, w shadow point
    float4 _MangaDots;    // x cell pixels, y sin, z cos, w on
    float4 _MangaHatch;   // x line spacing pixels, y sin, z cos, w width (0 = off)
    float4 _MangaCross;   // x sin, y cos, z width (0 = off)
    float4 _MangaNoise;   // x wobble, y wobble cell pixels, z tone noise, w paper grain
    float4 _MangaTarget;  // xy target pixels, z hatch start, w cross-hatch start

    float2 Rotate(float2 p, float s, float c)
    {
        return float2(p.x * c - p.y * s, p.x * s + p.y * c);
    }

    float Hash(float2 p)
    {
        return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
    }

    float ValueNoise(float2 p)
    {
        float2 i = floor(p);
        float2 f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        float a = Hash(i);
        float b = Hash(i + float2(1.0, 0.0));
        float c = Hash(i + float2(0.0, 1.0));
        float d = Hash(i + float2(1.0, 1.0));
        return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
    }

    float Wobble(float2 pixel, float seed)
    {
        return (ValueNoise(pixel / _MangaNoise.y + seed) - 0.5) * _MangaNoise.x;
    }

    // Area-correct dot: coverage of the cell matches darkness up to 50%.
    half Dots(float2 cellUV, half darkness)
    {
        float dist = length(frac(cellUV) - 0.5);
        float radius = sqrt(darkness / PI);
        float aa = fwidth(dist);
        return 1.0 - smoothstep(radius - aa, radius + aa, dist);
    }

    half Tone(float2 pixel, half darkness)
    {
        float2 cellUV = Rotate(pixel, _MangaDots.y, _MangaDots.z) / _MangaDots.x;
        cellUV += Wobble(pixel, 0.0) * 0.5;
        half inverted = step(0.5, darkness);
        half dots = Dots(cellUV, lerp(darkness, 1.0 - darkness, inverted));
        return lerp(dots, 1.0 - dots, inverted) * _MangaDots.w;
    }

    half Lines(float2 pixel, float s, float c, half width, float seed)
    {
        float lineV = Rotate(pixel, s, c).y / _MangaHatch.x;
        float edge = abs(frac(lineV + Wobble(pixel, seed)) - 0.5) * 2.0;
        float aa = fwidth(lineV) * 2.0;
        half coverage = 1.0 - smoothstep(width - aa, width + aa, edge);
        return coverage * step(1e-3, width);
    }

    // Grows from 0 at the start depth to the full width at the black point.
    half LineWidth(half shadow, half start, half width)
    {
        return saturate((shadow - start) / max(1.0 - start, 1e-3)) * width;
    }

    half3 Manga(float2 uv, half3 color)
    {
        // Bands are judged on display brightness, not linear light.
        half3 display = saturate(color);
        #if !UNITY_COLORSPACE_GAMMA
            display = LinearToSRGB(display);
        #endif
        half luma = Luminance(display);

        half range = max(_MangaBands.y - _MangaBands.x, 1e-3);
        half darkness = 1.0 - saturate((luma - _MangaBands.x) / range);
        half steps = max(_MangaBands.z, 1.0);
        half stepped = round(darkness * steps) / steps;
        half grey = lerp(darkness, stepped, step(0.5, _MangaBands.z));

        // 0 at the shadow point, 1 at the black point.
        half shadowRange = max(_MangaBands.w - _MangaBands.x, 1e-3);
        half shadow = 1.0 - saturate((luma - _MangaBands.x) / shadowRange);
        half inShadow = step(luma, _MangaBands.w);

        float2 pixel = uv * _MangaTarget.xy;
        half rough = (Hash(floor(pixel)) - 0.5) * _MangaNoise.z * 0.5;
        half roughDark = saturate(darkness + rough);
        half roughShadow = saturate(shadow + rough);

        half dots = Tone(pixel, roughDark);
        half hatch = Lines(pixel, _MangaHatch.y, _MangaHatch.z, LineWidth(roughShadow, _MangaTarget.z, _MangaHatch.w), 13.1);
        half crossLines = Lines(pixel, _MangaCross.x, _MangaCross.y, LineWidth(roughShadow, _MangaTarget.w, _MangaCross.z), 47.3);
        half pattern = max(dots, max(hatch, crossLines));

        // With dots and hatching both off, shadows fall back to flat grey.
        half anyPattern = max(_MangaDots.w, step(1e-3, max(_MangaHatch.w, _MangaCross.z)));
        half shadowInk = lerp(grey, pattern, anyPattern);
        half ink = lerp(grey, shadowInk, inShadow);

        half speck = step(1.0 - _MangaNoise.w * 0.08, Hash(floor(pixel) + 31.7));
        ink = max(ink, speck);

        return lerp(_MangaPaper.rgb, _MangaInk.rgb, ink);
    }

    half4 FragFilter(Varyings IN) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
        half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, IN.texcoord, 0);
        half3 manga = Manga(IN.texcoord, source.rgb);
        return half4(lerp(source.rgb, manga, _MangaStrength), source.a);
    }

    half4 FragOverlay(Varyings IN) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
        half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, IN.texcoord, 0);
        half3 manga = Manga(IN.texcoord, source.rgb);
        return half4(lerp(source.rgb, source.rgb * manga, _MangaStrength), source.a);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "MangaFilter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragFilter
            ENDHLSL
        }

        Pass
        {
            Name "MangaOverlay"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOverlay
            ENDHLSL
        }
    }

    FallBack Off
}
