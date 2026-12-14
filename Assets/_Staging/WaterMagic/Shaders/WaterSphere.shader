// Anime water sphere: the first piece of water magic, a shield bubble. Unlit, every colour painted.
//
//   body     flat water colour in three toon bands (deep, body, shallow), lit by the scene's main light (or,
//            with Scene Light off, a fake light fixed in view space: always lit from the upper left)
//   rim      a fresnel band, more opaque than the body: the shell's edge (as Crab/VFXGeneric's shield rim)
//   lines    the Crab/GemStylised cell lines (Voronoi F1 minus smooth F1, cut at a threshold) on the sphere's
//            own surface, spun round its up axis with a slight twist: the angle grows with height, so the
//            cells shear into a swirl. Lines dim on the shadow side so they read as highlights.
//   layer 2  optional second set of lines at another scale, counter-spun
//   spec     a hard specular blob (the downloaded AureDev water's smoothstep(0.005, 0.01) idea, done flat)
//   foam     where the sphere cuts the ground or a body, a foam band from the depth texture (the AureDev
//            water's intersection foam)
//   wobble   a small stepped swell of the surface
//
// Time: the effect's StepClock if one is set (_VfxClock), else engine time. Step Rate holds it, only while
// StepTime.On (VfxHold): 0 smooth, 12 = on 2s, 8 = on 3s (skill anime-animation-timing). Spin, twist, layer 2 and wobble all read
// the same held time, so they step together.
//
// The far side's lines show faintly through the front. They are painted in the front pass from where the view ray
// leaves the sphere, so they can never land on top of the front; a second pass draws the shell only when the camera
// is inside it.
// Unity 6 / URP 17.

Shader "Crab/WaterSphere"
{
    Properties
    {
        [Header(Water)][Space(4)]
        _DeepColor ("Deep (shadow side)", Color) = (0.02, 0.20, 0.62, 1)
        _BodyColor ("Body", Color) = (0.07, 0.48, 0.96, 1)
        _ShallowColor ("Shallow (lit side)", Color) = (0.42, 0.84, 1, 1)
        [Toggle] _SceneLight ("Scene Light (off = fake view light)", Float) = 1
        _LightTint ("Light Colour Tint", Range(0, 1)) = 0.5
        _LightDir ("Fake Light (view space)", Vector) = (-0.45, 0.6, 0.65, 0)
        _DeepAt ("Deep Below", Range(-1, 1)) = -0.15
        _ShallowAt ("Shallow Above", Range(-1, 1)) = 0.5
        _Opacity ("Body Opacity", Range(0, 1)) = 0.5
        _Brightness ("Brightness (HDR, for bloom)", Range(0, 4)) = 1

        [Header(Rim)][Space(4)]
        _RimColor ("Rim", Color) = (0.70, 0.96, 1, 1)
        _RimWidth ("Rim Width", Range(0, 1)) = 0.28
        _RimOpacity ("Rim Opacity", Range(0, 1)) = 0.85

        [Header(Cell Lines)][Space(4)]
        _LineColor ("Line", Color) = (0.85, 1, 1, 1)
        _LineScale ("Line Cell Scale", Float) = 1.7
        _LineSmooth ("Line Smoothness (thickness)", Range(0, 1)) = 0.08
        _LineThreshold ("Line Threshold", Range(0, 0.1)) = 0.007
        _LineOpacity ("Line Opacity", Range(0, 1)) = 1
        _LineShade ("Line Dims in Shadow", Range(0, 1)) = 0.6
        _Spin ("Spin (turns per second)", Float) = 0.08
        _Twist ("Twist (turns top to bottom)", Float) = 0.12

        [Header(Layer 2)][Space(4)]
        _Layer2 ("Layer 2 Amount", Range(0, 1)) = 0
        _Layer2Scale ("Layer 2 Cell Scale", Float) = 4.5
        _Layer2Spin ("Layer 2 Spin (turns per second)", Float) = -0.13
        _Layer2Twist ("Layer 2 Twist", Float) = -0.2

        [Header(Specular)][Space(4)]
        _GlintColor ("Specular", Color) = (1, 1, 1, 1)
        _GlintSize ("Specular Cut (higher = smaller)", Range(0.8, 1)) = 0.985

        [Header(Foam)][Space(4)]
        _FoamColor ("Foam", Color) = (0.88, 1, 1, 1)
        _FoamWidth ("Foam Width (m, 0 = off)", Range(0, 1)) = 0.18

        [Header(Wobble)][Space(4)]
        _Wobble ("Wobble (fraction of radius)", Range(0, 0.2)) = 0.015
        _WobbleSpeed ("Wobble Speed", Float) = 1.6

        [Header(Timing and Back)][Space(4)]
        _StepRate ("Step Rate (0 smooth, 12 on 2s, 8 on 3s)", Float) = 0
        _BackFade ("Back Face Amount", Range(0, 1)) = 0.45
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
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Assets/_Staging/Gems/CrabGemCommon.hlsl"
        #include "Assets/_Staging/AnimeTiming/Shaders/VfxClock.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _BodyColor;
            half4 _ShallowColor;
            float  _SceneLight;
            half   _LightTint;
            float4 _LightDir;
            half  _DeepAt;
            half  _ShallowAt;
            half  _Opacity;
            half  _Brightness;
            half4 _RimColor;
            half  _RimWidth;
            half  _RimOpacity;
            half4 _LineColor;
            float _LineScale;
            half  _LineSmooth;
            half  _LineThreshold;
            half  _LineOpacity;
            half  _LineShade;
            float _Spin;
            float _Twist;
            half  _Layer2;
            float _Layer2Scale;
            float _Layer2Spin;
            float _Layer2Twist;
            half4 _GlintColor;
            half  _GlintSize;
            half4 _FoamColor;
            half  _FoamWidth;
            half  _Wobble;
            float _WobbleSpeed;
            float _StepRate;
            half  _BackFade;
            float _Seed;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 direction  : TEXCOORD0;  // unit direction from the centre, before the wobble
            float3 positionWS : TEXCOORD1;
            float3 normalWS   : TEXCOORD2;
            float  eyeDepth   : TEXCOORD3;
            half   fog        : TEXCOORD4;
        };

        // The held time every moving part reads.
        float WaterTime()
        {
            return VfxHold(VfxTime(), _StepRate);
        }

        // Voronoi F1 and smooth F1 in one pass, as Crab/GemStylised's, without the cell colour.
        float2 VoronoiEdges(float3 p, half smoothness, uint seed)
        {
            int3 baseCell = (int3)floor(p);
            float3 local = frac(p);
            float f1 = 8.0;
            float smoothF1 = 8.0;
            half k = max(smoothness, 1e-4);

            for (int z = -1; z <= 1; z++)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                int3 offset = int3(x, y, z);
                int3 cell = baseCell + offset;
                float3 feature = float3(GemRand3(seed, cell), GemRand3(seed ^ 0x1111u, cell), GemRand3(seed ^ 0x2222u, cell));
                float dist = length(float3(offset) + feature - local);
                half h = smoothstep(0.0, 1.0, 0.5 + 0.5 * (smoothF1 - dist) / k);
                smoothF1 = lerp(smoothF1, dist, h) - k * h * (1.0 - h);
                f1 = min(f1, dist);
            }
            return float2(f1, smoothF1);
        }

        // One set of cell lines on the sphere: turned round Y by spin, plus twist × height, then cut.
        half CellLines(float3 direction, float turns, float twist, float scale, uint seed)
        {
            float angle = (turns + twist * direction.y) * TWO_PI;
            float s;
            float c;
            sincos(angle, s, c);
            float3 p = float3(c * direction.x - s * direction.z, direction.y, s * direction.x + c * direction.z);
            float2 edges = VoronoiEdges(p * scale, _LineSmooth, seed);
            half t = (edges.x - edges.y) / 1.08;
            half w = max(fwidth(t) * 0.5, 1e-4);
            return smoothstep(_LineThreshold - w, _LineThreshold + w, t);
        }

        half Lines(float3 direction, float time, uint seed)
        {
            // Both always run: the lines use fwidth, which can't sit behind a branch.
            half first = CellLines(direction, _Spin * time, _Twist, _LineScale, seed);
            half second = CellLines(direction, _Layer2Spin * time, _Layer2Twist, _Layer2Scale, seed ^ 0x77u);
            return max(first, second * _Layer2);
        }

        Varyings WaterVertex(Attributes IN)
        {
            Varyings OUT = (Varyings)0;
            float3 direction = normalize(IN.positionOS.xyz);
            float t = WaterTime() * _WobbleSpeed;
            float swell = sin(direction.y * 5.0 + t * 2.3) * sin(direction.x * 4.0 - t * 1.7 + direction.z * 3.0);
            float3 positionOS = IN.positionOS.xyz * (1.0 + swell * _Wobble);

            OUT.positionWS = TransformObjectToWorld(positionOS);
            OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
            OUT.direction = direction;
            OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
            OUT.eyeDepth = -TransformWorldToView(OUT.positionWS).z;
            OUT.fog = ComputeFogFactor(OUT.positionCS.z);
            return OUT;
        }

        // Toon band of the fake light: deep, body or shallow.
        half3 Band(half lit)
        {
            half3 colour = lerp(_DeepColor.rgb, _BodyColor.rgb, step(_DeepAt, lit));
            return lerp(colour, _ShallowColor.rgb, step(_ShallowAt, lit));
        }

        // The far side: the deep colour and its lines, faint. Premultiplied.
        half4 FarSide(float3 direction, float time, uint seed)
        {
            half cellLine = Lines(direction, time, seed) * _LineOpacity;
            half3 colour = lerp(_DeepColor.rgb, _LineColor.rgb, cellLine) * _Brightness;
            half alpha = lerp(_Opacity * 0.5, 1.0, cellLine) * _BackFade;
            return half4(colour * alpha, alpha);
        }

        // Where the view ray through this point leaves the sphere (object space, radius 0.5), as a direction.
        float3 ExitDirection(float3 positionWS)
        {
            float3 p = TransformWorldToObject(positionWS);
            float3 d = normalize(p - TransformWorldToObject(GetCameraPositionWS()));
            float b = dot(p, d);
            float c = dot(p, p) - 0.25;
            float exit = -b + sqrt(max(b * b - c, 0.0));
            return normalize(p + d * exit);
        }

        bool CameraInside()
        {
            return length(TransformWorldToObject(GetCameraPositionWS())) < 0.5;
        }

        half4 FrontFragment(Varyings IN) : SV_Target
        {
            uint seed = (uint)_Seed;
            float time = WaterTime();
            float3 normalWS = normalize(IN.normalWS);
            float3 viewWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
            Light mainLight = GetMainLight();
            float3 light = _SceneLight > 0.5 ? mainLight.direction : normalize(TransformViewToWorldDir(_LightDir.xyz));
            half3 tint = _SceneLight > 0.5 ? lerp(half3(1, 1, 1), saturate(mainLight.color), _LightTint) : half3(1, 1, 1);

            half lit = dot(normalWS, light);
            half3 colour = Band(lit);
            half alpha = _Opacity;

            half rim = step(1.0 - _RimWidth, 1.0 - saturate(dot(normalWS, viewWS)));
            colour = lerp(colour, _RimColor.rgb, rim);
            alpha = lerp(alpha, _RimOpacity, rim);

            half shade = lerp(1.0, saturate(lit * 0.5 + 0.5), _LineShade);
            half cellLine = Lines(IN.direction, time, seed) * _LineOpacity * shade;
            colour = lerp(colour, _LineColor.rgb, cellLine);
            alpha = max(alpha, cellLine);

            half spec = step(_GlintSize, dot(normalWS, normalize(light + viewWS)));
            colour = lerp(colour, _GlintColor.rgb, spec);
            alpha = max(alpha, spec);

            float2 screenUV = IN.positionCS.xy / _ScaledScreenParams.xy;
            float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
            half foam = step(sceneDepth - IN.eyeDepth, _FoamWidth) * step(0.001, _FoamWidth);
            colour = lerp(colour, _FoamColor.rgb, foam);
            alpha = max(alpha, foam);

            colour = MixFog(colour * tint * _Brightness, IN.fog);

            // The far side, under the front in this same pass, so the order can't flip: the exit point of the view ray.
            half4 far = FarSide(ExitDirection(IN.positionWS), time, seed);
            far.rgb = MixFog(far.rgb, IN.fog);
            return half4(colour * alpha, alpha) + far * (1.0 - alpha);
        }

        // Seen from inside the sphere there are no front faces: this pass draws the shell around the camera.
        // From outside it draws nothing; the front pass paints the far side itself.
        half4 InsideFragment(Varyings IN) : SV_Target
        {
            clip(CameraInside() ? 1.0 : -1.0);
            half4 far = FarSide(IN.direction, WaterTime(), (uint)_Seed);
            far.rgb = MixFog(far.rgb, IN.fog);
            return far;
        }
        ENDHLSL

        Pass
        {
            Name "WaterSphereInside"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment InsideFragment
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {
            Name "WaterSphereFront"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment FrontFragment
            #pragma multi_compile_fog
            ENDHLSL
        }
    }

    // No FallBack: a silent fallback hides compile errors.
}
