// Anime screen effects, drawn by AnimeScreenFeature from AnimeScreen's channels. Do not assign to a material.
// Pass 0 composites, in order: the punch-in (a digital zoom toward the hit, done in compositing so no camera writer is
// touched), the colour wash behind the fighters, focus or speed lines, then the impact frame over everything.
// Pass 1 draws the fighters into the subject mask. A pixel is a subject if the mask has it or if it carries a
// character Object ID in the normals alpha (the ToonOutlinePost convention: at or above 0.5, below the no-line 0.995).

Shader "Hidden/Crab/AnimeScreen"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

    #define CharacterIdMin 0.5
    #define NoLineId 0.99
    #define TwoPi 6.2831853

    TEXTURE2D(_AnimeMask);

    float4 _AnimeFocus;      // xy focus uv, w aspect
    float4 _AnimeZoom;       // x zoom, yz centre uv
    float4 _AnimeImpact;     // x 0 off, 1 invert, 2 ink, 3 flat paper
    float4 _AnimeInk;
    float4 _AnimePaper;
    float4 _AnimeLines;      // x 0 off, 1 focus, 2 speed; y count; z inner radius; w seed
    float4 _AnimeLinesDir;   // xy screen direction, z 1 = behind the fighters
    float4 _AnimeLinesColour;
    float4 _AnimeWash;       // x 0 off, 1 flat, 2 duotone, 3 radial; y amount; z radius
    float4 _AnimeWashColour;
    float4 _AnimeWashColourB;

    float Hash(float n)
    {
        return frac(sin(n * 12.9898) * 43758.5453);
    }

    float Subject(float2 uv)
    {
        float mask = SAMPLE_TEXTURE2D_LOD(_AnimeMask, sampler_PointClamp, uv, 0).r;
        float id = SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_CameraNormalsTexture, uv, 0).a;
        float character = step(CharacterIdMin, id) * step(id, NoLineId);
        return max(mask, character);
    }

    half3 Wash(half3 colour, float subject, float2 uv)
    {
        if (_AnimeWash.x < 0.5) return colour;

        float background = (1.0 - subject) * _AnimeWash.y;
        half3 washed = _AnimeWashColour.rgb;
        float luma = Luminance(colour);
        if (_AnimeWash.x > 1.5) washed = lerp(_AnimeWashColourB.rgb, _AnimeWashColour.rgb, step(0.35, luma));

        float2 p = (uv - _AnimeFocus.xy) * float2(_AnimeFocus.w, 1.0);
        float inside = step(length(p), _AnimeWash.z);
        if (_AnimeWash.x > 2.5) washed = lerp(_AnimeWashColourB.rgb, _AnimeWashColour.rgb, inside);

        return lerp(colour, washed, background);
    }

    // Manga focus lines: wedges from the screen edge toward the focus, each stopping at its own radius beyond the
    // inner one, re-rolled whenever the seed steps.
    float FocusLines(float2 uv, float2 focus)
    {
        float2 p = (uv - focus) * float2(_AnimeFocus.w, 1.0);
        float r = length(p);
        float around = (atan2(p.y, p.x) / TwoPi + 0.5) * _AnimeLines.y;
        float cell = floor(around);
        float seed = _AnimeLines.w;
        float present = step(0.35, Hash(cell + seed * 7.13));
        float start = _AnimeLines.z + Hash(cell * 1.31 + seed) * 0.35;
        float width = 0.05 + Hash(cell * 2.71 + seed) * 0.35;
        float taper = saturate((r - start) / 0.4);
        float stroke = step(abs(frac(around) - 0.5), width * taper * 0.5);
        return present * stroke * step(start, r);
    }

    // Speed lines: thin dashes along the travel direction, in rows across it.
    float SpeedLines(float2 uv)
    {
        float2 p = (uv - 0.5) * float2(_AnimeFocus.w, 1.0);
        float2 along = normalize(_AnimeLinesDir.xy + 1e-5);
        float2 across = float2(-along.y, along.x);
        float row = dot(p, across) * _AnimeLines.y;
        float cell = floor(row);
        float seed = _AnimeLines.w;
        float present = step(0.55, Hash(cell + seed * 3.7));
        float start = (Hash(cell * 1.7 + seed) - 0.5) * 2.0;
        float span = 0.25 + Hash(cell * 2.3 + seed) * 0.6;
        float t = (dot(p, along) - start) / span;
        float inside = step(0.0, t) * step(t, 1.0);
        float thickness = 0.06 + 0.12 * Hash(cell * 3.1 + seed) * sin(saturate(t) * PI);
        return present * inside * step(abs(frac(row) - 0.5), thickness);
    }

    half3 Lines(half3 colour, float subject, float2 uv)
    {
        if (_AnimeLines.x < 0.5) return colour;

        float2 focus = _AnimeZoom.yz + (_AnimeFocus.xy - _AnimeZoom.yz) * _AnimeZoom.x;
        float stroke = _AnimeLines.x < 1.5 ? FocusLines(uv, focus) : SpeedLines(uv);
        stroke *= lerp(1.0, 1.0 - subject, _AnimeLinesDir.z);
        return lerp(colour, _AnimeLinesColour.rgb, stroke * _AnimeLinesColour.a);
    }

    // Ink: the fighters and anything brighter than white in the ink colour, the rest paper. Bright HDR effects go
    // to ink with the fighters, so the spark stays part of the silhouette.
    half3 Impact(half3 colour, float subject)
    {
        if (_AnimeImpact.x < 0.5) return colour;
        if (_AnimeImpact.x < 1.5) return 1.0 - saturate(colour);
        if (_AnimeImpact.x > 2.5) return _AnimePaper.rgb;

        float bright = step(1.2, Luminance(colour));
        return lerp(_AnimePaper.rgb, _AnimeInk.rgb, max(subject, bright));
    }

    half4 FragComposite(Varyings IN) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
        float2 uv = IN.texcoord;
        float2 zoomed = _AnimeZoom.yz + (uv - _AnimeZoom.yz) / max(_AnimeZoom.x, 1.0);
        half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, zoomed, 0);
        float subject = Subject(zoomed);

        half3 colour = Wash(source.rgb, subject, zoomed);
        colour = Lines(colour, subject, uv);
        colour = Impact(colour, subject);
        return half4(colour, source.a);
    }

    struct MaskAttributes
    {
        float4 positionOS : POSITION;
    };

    float4 VertMask(MaskAttributes input) : SV_POSITION
    {
        return TransformObjectToHClip(input.positionOS.xyz);
    }

    half4 FragMask() : SV_Target
    {
        return 1;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "AnimeScreenComposite"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite
            ENDHLSL
        }

        Pass
        {
            Name "AnimeScreenMask"
            HLSLPROGRAM
            #pragma vertex VertMask
            #pragma fragment FragMask
            ENDHLSL
        }
    }

    FallBack Off
}
