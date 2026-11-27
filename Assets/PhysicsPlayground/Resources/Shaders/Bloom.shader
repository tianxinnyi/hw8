Shader "PhysicsPlayground/Bloom"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold;
    float _Blur;
    float _Intensity;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert (appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord.xy;
        return o;
    }

    fixed4 fragThreshold (v2f i) : SV_Target
    {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        float b = max(c.r, max(c.g, c.b));
        float f = saturate((b - _Threshold) / max(_Threshold, 0.001));
        return fixed4(c * f, 1.0);
    }

    fixed4 fragBlurH (v2f i) : SV_Target
    {
        float2 d = float2(_MainTex_TexelSize.x * _Blur, 0.0);
        float3 c = tex2D(_MainTex, i.uv).rgb * 0.2270270270;
        c += tex2D(_MainTex, i.uv + d * 1.3846153846).rgb * 0.3162162162;
        c += tex2D(_MainTex, i.uv - d * 1.3846153846).rgb * 0.3162162162;
        c += tex2D(_MainTex, i.uv + d * 3.2307692308).rgb * 0.0702702703;
        c += tex2D(_MainTex, i.uv - d * 3.2307692308).rgb * 0.0702702703;
        return fixed4(c, 1.0);
    }

    fixed4 fragBlurV (v2f i) : SV_Target
    {
        float2 d = float2(0.0, _MainTex_TexelSize.y * _Blur);
        float3 c = tex2D(_MainTex, i.uv).rgb * 0.2270270270;
        c += tex2D(_MainTex, i.uv + d * 1.3846153846).rgb * 0.3162162162;
        c += tex2D(_MainTex, i.uv - d * 1.3846153846).rgb * 0.3162162162;
        c += tex2D(_MainTex, i.uv + d * 3.2307692308).rgb * 0.0702702703;
        c += tex2D(_MainTex, i.uv - d * 3.2307692308).rgb * 0.0702702703;
        return fixed4(c, 1.0);
    }

    fixed4 fragComposite (v2f i) : SV_Target
    {
        float3 base = tex2D(_MainTex, i.uv).rgb;
        float3 bloom = tex2D(_BloomTex, i.uv).rgb;
        return fixed4(base + bloom * _Intensity, 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragThreshold
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlurH
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlurV
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG
        }
    }
}