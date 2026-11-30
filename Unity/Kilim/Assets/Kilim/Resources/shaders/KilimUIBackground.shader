// Kilim: canlı arka plan — kayan kilim deseni, üstten sıcak ışık huzmeleri, yumuşak nefes alan parıltı.
Shader "Kilim/UIBackground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
        _Tile ("Tile Size (canvas units)", Float) = 360
        _Drift ("Drift Speed", Vector) = (6, -4, 0, 0)
        _Warm ("Warm Light", Color) = (1, 0.86, 0.6, 0.38)
        _RayOrigin ("Ray Origin (canvas)", Vector) = (-700, 1250, 0, 0)
        _Height ("Canvas Height", Float) = 1920
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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
        ColorMask [_ColorMask]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            float _Tile, _Height;
            float4 _Drift, _RayOrigin;
            fixed4 _Warm;

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.worldPosition.xy;
                float2 uv = (p + _Drift.xy * _Time.y) / _Tile;
                half4 color = (tex2D(_MainTex, uv) + _TextureSampleAdd) * IN.color;
                // ışık huzmeleri: sol üstten yelpaze, yavaş dalgalanır
                float2 d = p - _RayOrigin.xy;
                float ang = atan2(d.y, d.x);
                float rays = 0.5 + 0.5 * sin(ang * 22.0 + _Time.y * 0.35) * sin(ang * 9.0 - _Time.y * 0.22);
                float fall = saturate(1.0 - length(d) / (_Height * 1.25));
                float top = saturate((p.y + _Height * 0.5) / _Height);
                float glow = fall * (0.55 + 0.45 * rays) * (0.85 + 0.15 * sin(_Time.y * 0.6));
                color.rgb = lerp(color.rgb, color.rgb * 0.9 + _Warm.rgb * 0.25, saturate(glow * _Warm.a * 2.0));
                color.rgb *= lerp(0.93, 1.03, top);
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
