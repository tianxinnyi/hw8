Shader "PhysicsPlayground/ParticleCPU"
{
    Properties
    {
        _Intensity ("强度", Float) = 1.0
        _Softness ("柔和度", Float) = 2.2
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Intensity;
            float _Softness;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 col : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.col = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 d = i.uv * 2.0 - 1.0;
                float r2 = dot(d, d);
                float a = pow(saturate(1.0 - r2), _Softness);
                float hot = pow(saturate(1.0 - r2 * 2.4), 3.0);
                float3 c = i.col.rgb * (a * 0.32 + hot * 0.5) * i.col.a * _Intensity;
                return float4(c, 1.0);
            }
            ENDCG
        }
    }
}
