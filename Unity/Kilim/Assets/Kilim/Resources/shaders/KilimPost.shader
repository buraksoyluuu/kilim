// Kilim post-processing (Built-in RP, OnRenderImage): HDR bloom (dual filter), sıcak renk tonlama, vinyet,
// film greni, anlık parlama (flash) ve kromatik vuruş (punch).
Shader "Hidden/KilimPost"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
        _BloomTex ("", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold, _Knee, _Intensity, _Vignette, _Grain, _Saturation, _Flash, _Chroma, _Exposure;
    float4 _FlashColor, _Lift, _Gain;

    half3 Prefilter(half3 c)
    {
        half br = max(c.r, max(c.g, c.b));
        half rq = clamp(br - _Threshold + _Knee, 0, 2.0 * _Knee);
        rq = (rq * rq) / (4.0 * _Knee + 1e-4);
        half contrib = max(rq, br - _Threshold) / max(br, 1e-4);
        return c * contrib;
    }

    half4 FragPrefilter(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy * 0.5;
        half3 c = tex2D(_MainTex, i.uv + float2(-o.x, -o.y)).rgb + tex2D(_MainTex, i.uv + float2(o.x, -o.y)).rgb
                + tex2D(_MainTex, i.uv + float2(-o.x, o.y)).rgb + tex2D(_MainTex, i.uv + float2(o.x, o.y)).rgb;
        return half4(Prefilter(c * 0.25), 1);
    }

    half4 FragDown(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy;
        half3 s = tex2D(_MainTex, i.uv).rgb * 4.0;
        s += tex2D(_MainTex, i.uv + float2(-o.x, -o.y)).rgb;
        s += tex2D(_MainTex, i.uv + float2(o.x, -o.y)).rgb;
        s += tex2D(_MainTex, i.uv + float2(-o.x, o.y)).rgb;
        s += tex2D(_MainTex, i.uv + float2(o.x, o.y)).rgb;
        return half4(s * 0.125, 1);
    }

    half4 FragUp(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy;
        half3 s = tex2D(_MainTex, i.uv + float2(-o.x * 2.0, 0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(-o.x, o.y)).rgb * 2.0;
        s += tex2D(_MainTex, i.uv + float2(0, o.y * 2.0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(o.x, o.y)).rgb * 2.0;
        s += tex2D(_MainTex, i.uv + float2(o.x * 2.0, 0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(o.x, -o.y)).rgb * 2.0;
        s += tex2D(_MainTex, i.uv + float2(0, -o.y * 2.0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(-o.x, -o.y)).rgb * 2.0;
        return half4(s / 12.0, 1);
    }

    float Hash(float2 p)
    {
        return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
    }

    half4 FragComposite(v2f_img i) : SV_Target
    {
        float2 uv = i.uv;
        float2 dc = uv - 0.5;
        half3 c;
        if (_Chroma > 0.0005)
        {
            float2 off = dc * _Chroma;
            c.r = tex2D(_MainTex, uv + off).r;
            c.g = tex2D(_MainTex, uv).g;
            c.b = tex2D(_MainTex, uv - off).b;
        }
        else c = tex2D(_MainTex, uv).rgb;
        c += tex2D(_BloomTex, uv).rgb * _Intensity;
        c *= _Exposure;
        // sıcak tonlama: gölgeler kahveye, ışıklar bala
        c = c * _Gain.rgb + _Lift.rgb * (1.0 - c);
        half l = dot(c, half3(0.299, 0.587, 0.114));
        c = lerp(l.xxx, c, _Saturation);
        // vinyet
        float v = saturate(1.0 - dot(dc, dc) * _Vignette);
        c *= lerp(0.82, 1.0, v * v);
        // film greni
        float g = Hash(uv * _ScreenParams.xy + frac(_Time.y * 7.0) * 113.0) - 0.5;
        c += g * _Grain;
        c = lerp(c, _FlashColor.rgb, _Flash);
        return half4(saturate(c), 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragPrefilter
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragDown
               ENDCG }
        Pass { Blend One One
               CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragUp
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment FragComposite
               ENDCG }
    }
    Fallback Off
}
