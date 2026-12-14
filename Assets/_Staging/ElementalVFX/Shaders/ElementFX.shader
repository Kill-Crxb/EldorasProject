// Crab/ElementFX: the particle shader for the elemental shells (Elemental_VFX_Plan.md). Lessons from Cartoon FX 2,
// done in the house style (flat tones, hard edges, stepped time):
//
// - Fade by shape, not by see-through: particle alpha scales the shape value before the hard cut, so a fading
//   particle shrinks with a crisp edge. Tones are measured inside what is left, so the bands keep their proportion.
// - Dissolve map per layer: a weighted mix of noise, the shape's own value and V (for grow-in along a mesh), cut by
//   Custom1.x over life, with a hot edge band. Double dissolve (Custom1.y = band width) keeps only a band, so a solid
//   shape eats itself from the middle (CFX puddles and rings).
// - Shadow sweep: Custom1.z pushes pixels down a tone where noise is under it, so shading can roll across a cloud
//   over its life (CFX "second colour").
// - Toon light: mesh normals (crystals, rocks) or a fake sphere normal on a billboard (smoke balls, orbs), lit by the
//   scene's main light into the same three tones, plus an optional hard rim band.
// - Time: scroll and noise read _VfxClock (VfxClock.hlsl) so they step with the effect's StepClock.
//
// Particles: Custom Vertex Streams = Position, Normal, Color, UV, Custom1.xyzw (packs as TEXCOORD0.zw + TEXCOORD1.xy).
// x dissolve, y band width, z shadow sweep, w per-particle seed. Materials not on a particle system set _UseCustom 0.
// Transparent queue, no depth passes, so effects never cut ToonOutlinePost lines; _ZWrite On for solid mesh shards.

Shader "Crab/ElementFX"
{
    Properties
    {
        [Header(Shape)]
        _MainTex ("Shape (red x alpha)", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _NoiseScale ("Noise scale", Float) = 1
        _Scroll ("Scroll per second (shape xy, noise zw)", Vector) = (0, 0, 0, 0)
        _Distort ("Noise distortion of the shape", Range(0, 0.5)) = 0

        [Header(Tones)]
        [HDR] _ColorDark ("Dark tone", Color) = (0.1, 0.25, 0.6, 1)
        [HDR] _ColorMid ("Mid tone", Color) = (0.2, 0.55, 0.95, 1)
        [HDR] _ColorBright ("Bright tone", Color) = (0.8, 0.95, 1, 1)
        _Glow ("Bright tone HDR boost", Float) = 1
        _Steps ("Cutoff, mid from, bright from, edge AA (px)", Vector) = (0.12, 0.35, 0.7, 1)
        _Opacity ("Opacity", Range(0, 1)) = 1

        [Header(Light)]
        [Enum(Off, 0, Mesh normal, 1, Sphere billboard, 2)] _Lit ("Toon light", Float) = 0
        _LitAmount ("Light vs shape value", Range(0, 1)) = 1
        _Rim ("Rim band width", Range(0, 1)) = 0
        [HDR] _RimColor ("Rim colour", Color) = (1, 1, 1, 1)

        [Header(Dissolve)]
        _DissolveMap ("Dissolve map weights (noise, value, V)", Vector) = (1, 0, 0, 0)
        _Dissolve ("Dissolve (added to Custom1.x)", Range(0, 1)) = 0
        _EdgeWidth ("Edge band width", Range(0, 0.3)) = 0.06
        [HDR] _EdgeColor ("Edge colour", Color) = (1, 1, 1, 1)
        [Toggle] _DoubleDissolve ("Double dissolve (Custom1.y = band)", Float) = 0
        _Sweep ("Shadow sweep (added to Custom1.z)", Range(0, 1)) = 0
        _SweepDepth ("Shadow sweep depth (tone units)", Range(0, 1)) = 0.4

        [Header(Render)]
        _UseCustom ("Read particle custom data", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 10
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth write", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ElementFX"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Staging/AnimeTiming/Shaders/VfxClock.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float _NoiseScale;
            float4 _Scroll;
            float _Distort;
            half4 _ColorDark;
            half4 _ColorMid;
            half4 _ColorBright;
            float _Glow;
            float4 _Steps;
            float _Opacity;
            float _Lit;
            float _LitAmount;
            float _Rim;
            half4 _RimColor;
            float4 _DissolveMap;
            float _Dissolve;
            float _EdgeWidth;
            half4 _EdgeColor;
            float _DoubleDissolve;
            float _Sweep;
            float _SweepDepth;
            float _UseCustom;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 custom : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uv = input.uv;
                output.custom = float4(input.uv.zw, input.uv1.xy) * _UseCustom;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half3 Tone(float value)
            {
                if (value >= _Steps.z) return _ColorBright.rgb * _Glow;
                if (value >= _Steps.y) return _ColorMid.rgb;
                return _ColorDark.rgb;
            }

            // The billboard's fake sphere normal: the quad's UV disc bulged toward the camera, turned into world space.
            float3 SphereNormal(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float3 nView = float3(p, sqrt(saturate(1.0 - dot(p, p))));
                return normalize(mul((float3x3)UNITY_MATRIX_I_V, nView));
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float t = VfxTime();
                float4 custom = input.custom;
                float2 uv = input.uv.xy;

                float2 noiseUV = uv * _NoiseScale + _Scroll.zw * t + custom.w * float2(17.13, 9.71);
                float noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).r;

                float2 shapeUV = uv * _MainTex_ST.xy + _MainTex_ST.zw + _Scroll.xy * t + (noise - 0.5) * _Distort;
                half4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, shapeUV);
                float value = shape.r * shape.a;

                // Fade by shape: alpha scales the value, then the hard cut with a pixel of AA.
                float fade = input.color.a;
                float shaped = value * fade;
                float cut = _Steps.x;
                float aa = max(fwidth(shaped), 1e-4) * _Steps.w;
                float alpha = _Steps.w > 0.0 ? smoothstep(cut - aa, cut + aa, shaped) : step(cut, shaped);

                // Dissolve map, cut by Custom1.x; double dissolve keeps only a band above the cut.
                float3 weights = _DissolveMap.xyz;
                float map = dot(weights, float3(noise, value, uv.y)) / max(dot(weights, 1.0), 1e-4);
                float dissolve = saturate(_Dissolve + custom.x) * (1.0 + _EdgeWidth);
                float survive = map - dissolve;
                alpha *= step(0.0, survive);
                if (_DoubleDissolve > 0.5 && custom.y > 0.0) alpha *= step(survive, custom.y);
                clip(alpha * _Opacity - 0.001);

                // Tone: where this pixel sits inside the visible shape, or the toon light, then the shadow sweep.
                float inside = saturate((shaped - cut) / max(fade - cut, 1e-3));
                float3 normal = _Lit > 1.5 ? SphereNormal(uv) : normalize(input.normalWS) * (IS_FRONT_VFACE(frontFace, 1.0, -1.0));
                Light light = GetMainLight();
                float lit = saturate(dot(normal, light.direction) * 0.5 + 0.5);
                float tone = _Lit > 0.5 ? lerp(inside, lit, _LitAmount) : inside;
                float sweep = saturate(_Sweep + custom.z);
                tone -= step(noise, sweep) * step(0.001, sweep) * _SweepDepth;

                half3 colour = Tone(tone);
                if (_Rim > 0.0)
                {
                    float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                    float facing = abs(dot(normal, view));
                    colour = facing < _Rim ? _RimColor.rgb : colour;
                }

                bool edge = dissolve > 0.0 && survive < _EdgeWidth;
                colour = edge ? _EdgeColor.rgb : colour;
                colour *= input.color.rgb;
                colour = MixFog(colour, input.fog);
                return half4(colour, alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
