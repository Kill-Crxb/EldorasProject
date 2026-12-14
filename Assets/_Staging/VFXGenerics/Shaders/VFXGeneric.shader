// One unlit shader for the VFX Generics meshes and for particles (VFX_Generics_Catalogue.md §4). The shape texture
// (red x alpha, so both white-on-alpha masks and plain grey textures work) times vertex alpha gives a value that is
// cut into up to three flat tones with a hard edge (house rule: flat colour, hard shapes). On top: UV scroll, noise
// distortion, noise dissolve with a coloured edge band (B08), optional fresnel rim for shells (B07) and pixelation (B02).
//
// Particles: put Custom1.xy into TEXCOORD0.zw (Custom Vertex Streams). z adds to Dissolve, w shifts the shape along
// V, so a particle can burn out or scroll over its life without a material per particle.
// Transparent queue, no depth passes: effects never cut ToonOutlinePost lines. Additive = Src One / Dst One.

Shader "Crab/VFXGeneric"
{
    Properties
    {
        [Header(Shape)]
        _MainTex ("Shape (red x alpha)", 2D) = "white" {}
        _Scroll ("Scroll UV per second (shape xy, noise zw)", Vector) = (0, 0, 0, 0)
        _PixelCells ("Pixel cells across UV (0 off)", Float) = 0

        [Header(Noise and dissolve)]
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Distort ("Noise distortion", Range(0, 0.5)) = 0
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _EdgeWidth ("Dissolve edge width", Range(0, 0.3)) = 0.05
        [HDR] _EdgeColor ("Dissolve edge colour", Color) = (4, 2, 0.5, 1)

        [Header(Tones)]
        [HDR] _ColorDark ("Dark tone", Color) = (0.6, 0.2, 0.05, 1)
        [HDR] _ColorMid ("Mid tone", Color) = (1.5, 0.6, 0.1, 1)
        [HDR] _ColorBright ("Bright tone", Color) = (3, 2.4, 1.2, 1)
        _Steps ("Cutoff, mid from, bright from, edge softness", Vector) = (0.1, 0.4, 0.75, 0)
        _Fresnel ("Fresnel rim", Range(0, 1)) = 0

        [Header(Blend)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "VFXGeneric"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _NoiseTex_ST;
            float4 _Scroll;
            float _PixelCells;
            float _Distort;
            float _Dissolve;
            float _EdgeWidth;
            half4 _EdgeColor;
            half4 _ColorDark;
            half4 _ColorMid;
            half4 _ColorBright;
            float4 _Steps;
            float _Fresnel;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 color : COLOR;
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Both faces count, so a Cull Off shell rims the same from inside and out.
            float Rim(Varyings input)
            {
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                return 1.0 - abs(dot(normalize(input.normalWS), view));
            }

            half3 Tone(float value)
            {
                if (value >= _Steps.z) return _ColorBright.rgb;
                if (value >= _Steps.y) return _ColorMid.rgb;
                return _ColorDark.rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv.xy;
                uv = _PixelCells > 0.5 ? (floor(uv * _PixelCells) + 0.5) / _PixelCells : uv;

                float2 noiseUV = uv * _NoiseTex_ST.xy + _NoiseTex_ST.zw + _Scroll.zw * _Time.y;
                float noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).r;

                float2 shapeUV = uv * _MainTex_ST.xy + _MainTex_ST.zw + _Scroll.xy * _Time.y;
                shapeUV += float2(0, input.uv.w) + (noise - 0.5) * _Distort;
                half4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, shapeUV);

                float value = shape.r * shape.a * input.color.a;
                value *= lerp(1.0, Rim(input), _Fresnel);

                // Dissolve 0 keeps everything (noise >= 0); 1 removes everything, edge band included.
                float dissolve = saturate(_Dissolve + input.uv.z) * (1.0 + _EdgeWidth);
                float survive = noise - dissolve;
                float alpha = _Steps.w > 0.0 ? smoothstep(_Steps.x, _Steps.x + _Steps.w, value) : step(_Steps.x, value);
                alpha *= step(0.0, survive);
                clip(alpha - 0.001);

                bool edge = dissolve > 0.0 && survive < _EdgeWidth;
                half3 colour = edge ? _EdgeColor.rgb : Tone(value);
                colour *= input.color.rgb;
                colour = MixFog(colour, input.fog);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
