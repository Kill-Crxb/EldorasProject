// Frieren-style hex barrier: separate hex panels (HexSphereMesh) with bright borders and an inner second line,
// nearly clear inside, a fresnel rim, and a few cells twinkling. Panels are flat: the scene's main light shades
// the ones facing away in one toon step, and a panel whose face catches the light toward the eye glints whole.
// Otherwise unlit: every colour painted.
//
// Impacts (HexShield.Hit): each hit is a direction and a start time in _HexHits. A cell lights when the hit's wave
// reaches it (distance / Ripple Speed after the hit), then fades over Cell Fade; only cells within Hit Radius react,
// weaker toward its edge. The whole cell reacts as one because every vertex of a cell carries its centre (uv1).
// Hit Bands > 0 cuts the reaction into flat steps. Lit cells move by Push along their centre (+ in, − out).
//
// The inside panels (a child renderer sorted first) get the same look scaled by Back Face Amount: faint for a
// sphere's far side, 1 for a wall that should look the same from behind.
// Unity 6 / URP 17.

Shader "Crab/HexShield"
{
    Properties
    {
        [Header(Panels)][Space(4)]
        _FillColor ("Fill", Color) = (0.72, 0.90, 1, 1)
        _FillOpacity ("Fill Opacity", Range(0, 1)) = 0.08
        _EdgeColor ("Border", Color) = (0.62, 0.88, 1, 1)
        _EdgeOpacity ("Border Opacity", Range(0, 1)) = 0.7
        _EdgeWidth ("Border Starts At", Range(0.5, 1)) = 0.88
        _InnerLine ("Inner Line At (0 = off)", Range(0, 1)) = 0.7
        _InnerWidth ("Inner Line Width", Range(0, 0.2)) = 0.04
        _Brightness ("Brightness (HDR, for bloom)", Range(0, 4)) = 1.2

        [Header(Scene Light)][Space(4)]
        _Shade ("Shade Away From Light", Range(0, 1)) = 0.35
        _LightTint ("Light Colour Tint", Range(0, 1)) = 0.5
        _GlintColor ("Panel Glint", Color) = (1, 1, 1, 1)
        _Glint ("Panel Glint Amount", Range(0, 1)) = 0.8
        _GlintSize ("Panel Glint Cut (higher = fewer)", Range(0.8, 1)) = 0.975

        [Header(Rim)][Space(4)]
        _RimColor ("Rim", Color) = (0.80, 0.95, 1, 1)
        _RimWidth ("Rim Width", Range(0, 1)) = 0.25
        _RimOpacity ("Rim Opacity", Range(0, 1)) = 0.4

        [Header(Impacts)][Space(4)]
        _HitColor ("Hit", Color) = (0.9, 1, 1, 1)
        _HitOpacity ("Hit Fill Opacity", Range(0, 1)) = 0.8
        _HitRadius ("Hit Radius (fraction of diameter)", Range(0.05, 2)) = 0.45
        _RippleSpeed ("Ripple Speed (diameters per second)", Float) = 2.2
        _CellFade ("Cell Fade (s)", Float) = 0.45
        _HitBands ("Hit Bands (0 smooth)", Float) = 0
        _Push ("Push (fraction of radius, + in)", Range(-0.2, 0.2)) = 0.04

        [Header(Twinkle)][Space(4)]
        _Twinkle ("Twinkle Amount", Range(0, 1)) = 0.35
        _TwinkleRate ("Twinkle Rate (per second)", Float) = 3

        [Header(Back)][Space(4)]
        _BackFade ("Back Face Amount", Range(0, 1)) = 0.2
        _Seed ("Seed", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Assets/_Staging/Gems/CrabGemCommon.hlsl"
        #include "Assets/_Staging/AnimeTiming/Shaders/VfxClock.hlsl"

        #define HEX_MAX_HITS 8

        CBUFFER_START(UnityPerMaterial)
            half4 _FillColor;
            half  _FillOpacity;
            half4 _EdgeColor;
            half  _EdgeOpacity;
            half  _EdgeWidth;
            half  _InnerLine;
            half  _InnerWidth;
            half  _Brightness;
            half  _Shade;
            half  _LightTint;
            half4 _GlintColor;
            half  _Glint;
            half  _GlintSize;
            half4 _RimColor;
            half  _RimWidth;
            half  _RimOpacity;
            half4 _HitColor;
            half  _HitOpacity;
            float _HitRadius;
            float _RippleSpeed;
            float _CellFade;
            float _HitBands;
            float _Push;
            half  _Twinkle;
            float _TwinkleRate;
            half  _BackFade;
            float _Seed;
        CBUFFER_END

        // Per renderer, from HexShield: xyz the hit's direction from the centre, w its start time; and the held now.
        float4 _HexHits[HEX_MAX_HITS];
        float _HexNow;
        float _HexSide;  // +1 this renderer draws the near side, -1 the far side (HexShield sets it; 0 = near)

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 radial     : TEXCOORD0;
            float3 centre     : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 smoothWS   : TEXCOORD1;  // the round sphere's normal, for the rim
            float3 panelWS    : TEXCOORD6;  // the panel's flat normal, for light and glint
            float  radial     : TEXCOORD2;
            float  hit        : TEXCOORD3;
            float  twinkle    : TEXCOORD4;
            half   fog        : TEXCOORD5;
        };

        // How lit a cell is by all the hits. Distances are chords on the 1 m sphere (0..1 = one diameter).
        float Reaction(float3 centre)
        {
            float total = 0.0;
            for (int i = 0; i < HEX_MAX_HITS; i++)
            {
                float4 hit = _HexHits[i];
                float dist = length(centre - hit.xyz) * 0.5;
                float local = _HexNow - hit.w - dist / max(_RippleSpeed, 0.01);
                float fade = step(0.0, local) * saturate(1.0 - local / max(_CellFade, 0.01));
                float near = saturate(1.0 - dist / _HitRadius);
                total = max(total, fade * near);
            }
            if (_HitBands < 0.5) return total;
            return ceil(total * _HitBands - 0.001) / _HitBands;
        }

        // A few cells glow brighter for a moment, each on its own beat.
        float Twinkle(float3 centre)
        {
            uint seed = (uint)_Seed;
            int3 cell = (int3)round(centre * 1000.0);
            float phase = GemRand3(seed, cell);
            float beat = floor(VfxTime() * _TwinkleRate + phase * 7.0);
            return step(0.9, GemRand3(seed ^ (uint)beat, cell)) * _Twinkle;
        }

        Varyings HexVertex(Attributes IN)
        {
            Varyings OUT = (Varyings)0;
            float3 centre = normalize(IN.centre);
            float hit = Reaction(centre);
            float3 positionOS = IN.positionOS.xyz - centre * hit * _Push * 0.5;

            OUT.positionWS = TransformObjectToWorld(positionOS);
            OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
            OUT.smoothWS = TransformObjectToWorldNormal(normalize(IN.positionOS.xyz));
            OUT.panelWS = TransformObjectToWorldNormal(centre);
            OUT.radial = IN.radial.x;
            OUT.hit = hit;
            OUT.twinkle = Twinkle(centre);
            OUT.fog = ComputeFogFactor(OUT.positionCS.z);
            return OUT;
        }

        // 1 on the border and the inner line, 0 elsewhere, anti-aliased a pixel wide.
        half Lines(float radial)
        {
            float w = max(fwidth(radial), 1e-4);
            half border = smoothstep(_EdgeWidth - w, _EdgeWidth + w, radial);
            half inner = 1.0 - smoothstep(_InnerWidth * 0.5, _InnerWidth * 0.5 + w, abs(radial - _InnerLine));
            return max(border, inner * step(0.001, _InnerLine));
        }

        // The full look: panels lit by the scene's main light, panel glints, rim, hits and twinkles. Both faces use it;
        // the inside (side -1) turns its panels round and is scaled by Back Face Amount.
        half4 Shade(Varyings IN, half amount, half side)
        {
            half lines = Lines(IN.radial);
            half3 colour = lerp(_FillColor.rgb, _EdgeColor.rgb, lines);
            half alpha = lerp(_FillOpacity, _EdgeOpacity, lines);

            float3 viewWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
            Light mainLight = GetMainLight();
            float3 panel = normalize(IN.panelWS) * side;
            half lit = step(0.0, dot(panel, mainLight.direction));
            colour *= lerp(1.0 - _Shade, 1.0, lit) * lerp(half3(1, 1, 1), saturate(mainLight.color), _LightTint);
            half glint = step(_GlintSize, dot(panel, normalize(mainLight.direction + viewWS))) * _Glint;
            colour = lerp(colour, _GlintColor.rgb, glint);
            alpha = max(alpha, glint * lerp(0.6, 1.0, lines));

            half rim = step(1.0 - _RimWidth, 1.0 - abs(dot(normalize(IN.smoothWS), viewWS)));
            colour = lerp(colour, _RimColor.rgb, rim * _RimOpacity);
            alpha = max(alpha, rim * _RimOpacity);

            half glow = max(IN.hit, IN.twinkle);
            colour = lerp(colour, _HitColor.rgb, glow);
            alpha = max(alpha, lerp(glow * _HitOpacity, glow, lines));

            colour = MixFog(colour * _Brightness * (1.0 + 2.0 * IN.hit), IN.fog);
            alpha *= amount;
            return half4(colour * alpha, alpha);
        }

        // Cull Off: the side is read from the panel's outward normal, never from the winding. A panel facing the
        // camera is the near side, one facing away the far side (a sphere's back, or a wall seen from behind),
        // scaled by Back Face Amount. Each renderer keeps only its own side: _HexSide -1 the far, else the near.
        half4 HexFragment(Varyings IN) : SV_Target
        {
            float3 viewWS = GetWorldSpaceViewDir(IN.positionWS);
            half side = dot(IN.panelWS, viewWS) >= 0.0 ? 1.0 : -1.0;
            half wanted = _HexSide < -0.5 ? -1.0 : 1.0;
            clip(side * wanted);
            return Shade(IN, side > 0.0 ? 1.0 : _BackFade, side);
        }
        ENDHLSL

        // The far side is a second renderer (the Inside child, same mesh, sortingOrder -1) so it always draws before
        // the near side. Two passes in one material can't promise that order.
        Pass
        {
            Name "HexShield"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HexVertex
            #pragma fragment HexFragment
            #pragma multi_compile_fog
            ENDHLSL
        }
    }

    // No FallBack: a silent fallback hides compile errors.
}
