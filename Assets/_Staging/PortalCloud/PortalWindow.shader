// A window into deep space through any flat mesh (made for a quad). The quad
// cuts its shape from a signed distance (ellipse or star, with an optional
// hole) and rims it with a glow; inside, star layers and a nebula sit at real
// depths behind the surface. Each layer is read where the view ray would cross
// a plane that far back, so the inside slides against the rim as the camera
// moves. Needs the mesh's normal, tangent and UVs (the built-in quad has them).
// _Open is a material slider; PortalCloudRenderer overrides it with its phase
// when this is its window.

Shader "Crab/PortalWindow"
{
    Properties
    {
        [Header(Shape)]
        [Enum(Ellipse, 0, Star, 1, Whole Mesh, 2)] _Shape ("Shape", Float) = 0
        _ShapeSize ("Shape Size (of the quad)", Range(0.1, 1)) = 0.8
        _Aspect ("Ellipse Aspect", Range(0.2, 3)) = 1.3
        [IntRange] _StarPoints ("Star Points", Range(3, 12)) = 4
        _StarPinch ("Star Pinch", Range(0, 1)) = 0.7
        _Rotation ("Rotation (turns)", Float) = 0
        _HoleRadius ("Hole Radius (of shape)", Range(0, 0.9)) = 0.3
        _HoleOffset ("Hole Offset", Vector) = (0, 0, 0, 0)
        _Open ("Open", Range(0, 1)) = 1
        _OpenStart ("Opens From Phase", Range(0, 0.95)) = 0.5

        [Header(Rim)]
        [HDR] _RimColor ("Rim Colour", Color) = (2.4, 1.6, 4.0, 1)
        _RimWidth ("Rim Line Width", Range(0.001, 0.1)) = 0.012
        _GlowWidth ("Glow Width", Range(0.001, 0.5)) = 0.06
        _GlowStrength ("Glow Strength", Range(0, 4)) = 1
        _HoleRim ("Rim the Hole", Range(0, 1)) = 1

        [Header(Inside)]
        [HDR] _VoidColor ("Void Colour", Color) = (0.02, 0.01, 0.08, 1)
        [HDR] _NebulaA ("Nebula Colour A", Color) = (0.25, 0.1, 0.9, 1)
        [HDR] _NebulaB ("Nebula Colour B", Color) = (1.0, 0.2, 0.6, 1)
        _NebulaScale ("Nebula Scale (1 per m)", Float) = 0.6
        _NebulaDepth ("Nebula Depth (m)", Float) = 6
        _NebulaCoverage ("Nebula Coverage", Range(0, 1)) = 0.45
        _NebulaStrength ("Nebula Strength", Range(0, 3)) = 1
        [IntRange] _StarLayers ("Star Layers", Range(1, 12)) = 6
        _StarNear ("Nearest Stars (m)", Float) = 0.5
        _StarFar ("Farthest Stars (m)", Float) = 10
        _StarScale ("Star Cells (1 per m)", Float) = 6
        _StarDensity ("Star Density", Range(0, 1)) = 0.35
        _StarSize ("Star Size", Range(0.01, 0.5)) = 0.12
        [HDR] _StarColor ("Star Colour", Color) = (3, 3, 3.5, 1)
        _Twinkle ("Twinkle", Range(0, 1)) = 0.5
        _Swirl ("Swirl (turns per s, deepest)", Float) = 0.01
        _InnerShade ("Darken Inside the Rim", Range(0, 1)) = 0.5

        [Header(Render)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PortalWindow"
            Tags { "LightMode" = "UniversalForward" }

            // Premultiplied: the inside covers, the glow only adds.
            // Queue is Transparent+10 so it draws after the portal's cloud shells:
            // neither writes depth, so plain distance sorting let the swirl paint over it.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Staging/GroundFog/FogNoise.hlsl"
            #include "Assets/_Staging/PortalCloud/PortalCommon.hlsl"

            float _WindowSpin;  // turns, set by PortalCloudRenderer; 0 when standalone

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _ShapeSize;
                float _Aspect;
                float _StarPoints;
                float _StarPinch;
                float _Rotation;
                float _HoleRadius;
                float4 _HoleOffset;
                float _Open;
                float _OpenStart;
                half4 _RimColor;
                float _RimWidth;
                float _GlowWidth;
                float _GlowStrength;
                float _HoleRim;
                half4 _VoidColor;
                half4 _NebulaA;
                half4 _NebulaB;
                float _NebulaScale;
                float _NebulaDepth;
                float _NebulaCoverage;
                float _NebulaStrength;
                float _StarLayers;
                float _StarNear;
                float _StarFar;
                float _StarScale;
                float _StarDensity;
                float _StarSize;
                half4 _StarColor;
                float _Twinkle;
                float _Swirl;
                float _InnerShade;
                float _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            // Ellipse distance, scaled back to roughly metres-of-quad by the short axis.
            float EllipseSDF(float2 p, float size)
            {
                float2 axes = size * float2(min(_Aspect, 1.0), min(1.0 / _Aspect, 1.0));
                return (length(p / axes) - 1.0) * min(axes.x, axes.y);
            }

            // Inigo Quilez's regular star; pinch picks the inner angle (0 fat, 1 spiky).
            float StarSDF(float2 p, float size)
            {
                float n = _StarPoints;
                float m = lerp(n, 2.0, _StarPinch);
                float an = PI / n;
                float en = PI / m;
                float2 acs = float2(cos(an), sin(an));
                float2 ecs = float2(cos(en), sin(en));
                float a = atan2(p.x, p.y);
                float bn = a - 2.0 * an * floor(a / (2.0 * an)) - an;
                p = length(p) * float2(cos(bn), abs(sin(bn)));
                p -= size * acs;
                p += ecs * clamp(-dot(p, ecs), 0.0, size * acs.y / ecs.y);
                return length(p) * sign(p.x);
            }

            float ShapeSDF(float2 p, float size)
            {
                float shape = _Shape < 0.5 ? EllipseSDF(p, size) : StarSDF(p, size);
                return _Shape > 1.5 ? -1.0 : shape;
            }

            // One star per cell at a hashed spot; most cells stay empty.
            float StarField(float2 p, float layer, float size)
            {
                float2 cell = floor(p);
                float2 spot = float2(FogHash21(cell + layer * 13.1), FogHash21(cell + layer * 7.7 + 3.3));
                float pick = FogHash21(cell + layer * 3.9 + 11.2);
                float twinkle = 1.0 - _Twinkle * (0.5 + 0.5 * sin(_Time.y * (2.0 + pick * 4.0) + pick * 40.0));
                float star = 1.0 - smoothstep(0.0, size * (0.4 + pick), length(frac(p) - spot));
                return star * step(1.0 - _StarDensity, pick) * twinkle;
            }

            // Metres of surface per unit of UV, from screen derivatives, so the
            // depths are in metres on any mesh and at any scale.
            float2 MetresPerUV(float3 positionWS, float2 uv)
            {
                float3 dpdx = ddx(positionWS);
                float3 dpdy = ddy(positionWS);
                float2 duvdx = ddx(uv);
                float2 duvdy = ddy(uv);
                float det = duvdx.x * duvdy.y - duvdx.y * duvdy.x;
                float safe = abs(det) > 1e-12 ? det : 1e-12;
                float3 dpdu = (dpdx * duvdy.y - dpdy * duvdx.y) / safe;
                float3 dpdv = (dpdy * duvdx.x - dpdx * duvdy.x) / safe;
                return float2(length(dpdu), length(dpdv));
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                o.tangentWS = float4(nrm.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float open = saturate((_Open - _OpenStart) / (1.0 - _OpenStart));
                float size = _ShapeSize * max(open, 1e-3);
                float2 q = PortalRotate((i.uv - 0.5) * 2.0, _Rotation + _WindowSpin);

                float shape = ShapeSDF(q, size);
                float hole = length(q - _HoleOffset.xy) - _HoleRadius * size;
                float sd = max(shape, -hole);
                float aa = max(fwidth(sd), 1e-4);
                float inside = saturate(0.5 - sd / aa);

                float holeRim = _HoleRim * step(1e-3, _HoleRadius);
                float rimDist = min(abs(shape), abs(hole) + (1.0 - holeRim) * 10.0);
                float rimLine = saturate(1.0 - (rimDist - _RimWidth) / aa);
                float glow = exp(-rimDist / _GlowWidth) * _GlowStrength;
                float rimOn = step(_Shape, 1.5) * saturate(open * 10.0);
                half3 rim = _RimColor.rgb * (rimLine + glow) * rimOn;

                // Tangent-space view: how far sideways a ray travels per metre of depth.
                float3 n = normalize(i.normalWS);
                float3 t = normalize(i.tangentWS.xyz);
                float3 b = cross(n, t) * i.tangentWS.w;
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float3 viewTS = float3(dot(view, t), dot(view, b), dot(view, n));
                float2 slide = -viewTS.xy / max(viewTS.z, 0.05);
                float2 plane = (i.uv - 0.5) * MetresPerUV(i.positionWS, i.uv);

                half3 color = _VoidColor.rgb;
                float2 nebula = PortalRotate(plane + slide * _NebulaDepth, _Swirl * _Time.y) * _NebulaScale;
                float cloud = saturate((FogFbm(nebula + _Time.y * 0.02) - _NebulaCoverage) / 0.3);
                color += lerp(_NebulaA.rgb, _NebulaB.rgb, FogFbm(nebula * 0.5 + 5.2)) * cloud * _NebulaStrength;

                [loop]
                for (int k = 0; k < (int)_StarLayers; k++)
                {
                    float f = (k + 0.5) / _StarLayers;
                    float depth = lerp(_StarNear, _StarFar, f * f);
                    float2 p = PortalRotate(plane + slide * depth, _Swirl * _Time.y * depth / max(_StarFar, 1e-3)) * _StarScale;
                    color += _StarColor.rgb * StarField(p, k, _StarSize * lerp(1.0, 0.4, f)) * lerp(1.0, 0.35, f);
                }

                color *= lerp(1.0, saturate(-sd / 0.2), _InnerShade);
                return half4(color * inside + rim, inside);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
