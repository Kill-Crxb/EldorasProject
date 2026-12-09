// The GlowBar look (GlowBar.cs): a dark pill track, a fill lit brighter through its middle with a slow shimmer, a hot
// leading edge, and a halo that spills past the track. Everything that changes per bar rides in the vertices, so one
// material serves every bar, batches, and works under masks:
//   uv0 = position in the track (px from its bottom-left) and the track's size
//   uv1 = fill 0-1, alarm 0-1, surge 0-1
// The fill colour (already blended toward the alarm colour) is the vertex colour.

Shader "CrabSystem/UI/GlowBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _TrackColor ("Track", Color) = (0.03, 0.04, 0.07, 0.8)
        _RimColor ("Track Rim", Color) = (1, 1, 1, 0.14)
        _GlowRadius ("Halo Radius (px)", Float) = 7
        _GlowStrength ("Halo Strength", Float) = 0.8
        _EdgeStrength ("Leading Edge", Float) = 1.1
        _ShimmerSpeed ("Shimmer Speed", Float) = 0.35
        _ShimmerStrength ("Shimmer Strength", Float) = 0.22
        _AlarmPulseSpeed ("Alarm Pulse Speed", Float) = 2.5

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        // Premultiplied: the halo adds light with no alpha of its own.
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "GlowBar"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float4 track : TEXCOORD0;
                float4 state : TEXCOORD1;
                float4 worldPosition : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _TrackColor;
            fixed4 _RimColor;
            float _GlowRadius;
            float _GlowStrength;
            float _EdgeStrength;
            float _ShimmerSpeed;
            float _ShimmerStrength;
            float _AlarmPulseSpeed;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.track = v.uv0;
                o.state = v.uv1;
                return o;
            }

            // Signed distance to a pill (a box with fully rounded ends) centred on the origin.
            float Pill(float2 p, float2 extent)
            {
                float r = min(extent.x, extent.y);
                float2 q = abs(p) - extent + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.track.xy;
                float2 size = max(i.track.zw, 1.0);
                float fill = saturate(i.state.x);
                float alarm = i.state.y;
                float surge = i.state.z;

                float aa = max(fwidth(p.x), 0.0001);
                float trackDist = Pill(p - size * 0.5, size * 0.5);
                float fillX = fill * size.x;
                float fillDist = max(trackDist, p.x - fillX);
                float hasFill = step(0.0001, fill);

                float inTrack = saturate(0.5 - trackDist / aa);
                float inFill = saturate(0.5 - fillDist / aa) * hasFill;
                float rim = saturate(1.0 - abs(trackDist + aa) / aa);

                float pulse = 0.5 + 0.5 * sin(_Time.y * _AlarmPulseSpeed * 6.2832);
                float bright = (1.0 + surge * 0.8) * (1.0 + alarm * pulse * 0.6);
                float3 tint = i.color.rgb;

                // Track, then its rim, as a premultiplied base.
                float3 rgb = _TrackColor.rgb * _TrackColor.a * inTrack;
                float a = _TrackColor.a * inTrack;
                rgb = lerp(rgb, _RimColor.rgb, _RimColor.a * rim);
                a = lerp(a, 1.0, _RimColor.a * rim);

                // Fill: brightest along a line just above the middle, darker toward the rim, with a slow shimmer.
                float v = p.y / size.y;
                float core = pow(saturate(1.0 - abs(v - 0.58) * 2.2), 2.0);
                float shimmer = pow(saturate(sin(p.x / size.y * 0.9 - _Time.y * _ShimmerSpeed * 6.2832)), 10.0);
                float3 body = tint * (0.55 + 0.65 * core) + shimmer * _ShimmerStrength * (tint + 0.3);
                rgb = lerp(rgb, body * bright, inFill);
                a = lerp(a, 1.0, inFill);

                // The leading edge: a hot, whiter strip where the fill stops.
                float edge = exp(-abs(p.x - fillX) / (size.y * 0.3)) * inTrack * hasFill;
                rgb += lerp(tint, 1.0, 0.55) * edge * _EdgeStrength * bright * (0.4 + 0.6 * core);

                // Halo: light spilling out from the fill, past the track's edge.
                float halo = exp(-max(fillDist, 0.0) / max(_GlowRadius, 0.01)) * (1.0 - inFill) * hasFill;
                rgb += tint * halo * _GlowStrength * bright;

                float4 colour = float4(rgb, a) * i.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                colour *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(colour.a + dot(colour.rgb, 1.0) - 0.001);
                #endif

                return colour;
            }
            ENDCG
        }
    }
}
