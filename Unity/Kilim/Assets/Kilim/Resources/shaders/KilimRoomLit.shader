// Kilim: gerçek 3B oda modeli (GLB) için hafif aydınlatmalı shader (Resources'ta: derlemeye kesin girer).
// Pişirilmiş ortam gölgesi (köşe rengi) × doku × renk; tek sıcak güneş + gök/yer yarımküre ışığı + hafif parlama + ışıma.
// Sahne ışığına ve URP'ye bağlı değil (her cihazda aynı görünür).
Shader "Kilim/RoomLit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Emission ("Emission", Color) = (0,0,0,0)
        _Gloss ("Gloss", Range(0,1)) = 0.1
        [HideInInspector] _SrcBlend ("_SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("_DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("_ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 wp : TEXCOORD2; fixed4 ao : COLOR; };
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; fixed4 _Emission; half _Gloss;
            // Oda koordinatlarında sol-üstten gelen sıcak güneş (Blender render'larıyla aynı yön hissi)
            static const float3 SunDir = normalize(float3(-0.45, 0.8, 0.35));
            static const float3 SunCol = float3(1.0, 0.9, 0.76);
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.ao = v.color;
                return o;
            }
            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float3 n = normalize(i.n) * (facing > 0 ? 1 : -1);
                // Pişmiş gölge bazı eşyalarda neredeyse sıfır çıktı (sofra kapkara görünüyordu): yalnız hafif bir derinlik ipucu
                float ao = 0.78 + 0.22 * saturate(i.ao.r * 2.5);
                float sun = saturate(dot(n, SunDir));
                float3 sky = lerp(float3(0.66, 0.6, 0.54), float3(0.94, 0.94, 0.96), n.y * 0.5 + 0.5);
                float3 light = sky * (0.55 + 0.45 * ao) * ao + SunCol * sun * (0.35 + 0.65 * ao) * 0.95;
                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float spec = pow(saturate(dot(n, normalize(SunDir + v))), 32) * _Gloss * ao;
                fixed3 c = tex.rgb * light * 1.12 + spec * SunCol + _Emission.rgb;   // telefonda karanlık görünüyordu
                return fixed4(c, tex.a);
            }
            ENDCG
        }
    }
}
