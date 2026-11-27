Shader "PhysicsPlayground/Floor"
{
    Properties
    {
        _BaseColor ("底色", Color) = (0.016, 0.026, 0.038, 1)
        _GridColor ("细网格", Color) = (0.09, 0.24, 0.29, 1)
        _MajorColor ("主网格", Color) = (0.14, 0.44, 0.52, 1)
        _CellSize ("细网格间距", Float) = 0.5
        _MajorSize ("主网格间距", Float) = 2.5
        _FadeStart ("开始淡出距离", Float) = 9
        _FadeEnd ("完全淡出距离", Float) = 26
        _GlowCenter ("中心辉光", Color) = (0.04, 0.15, 0.20, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _BaseColor;
            float4 _GridColor;
            float4 _MajorColor;
            float _CellSize;
            float _MajorSize;
            float _FadeStart;
            float _FadeEnd;
            float4 _GlowCenter;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float GridMask(float2 coord, float scale)
            {
                float2 c = coord / scale;
                float2 g = abs(frac(c - 0.5) - 0.5) / max(fwidth(c), 1e-4);
                float l = 1.0 - min(min(g.x, g.y), 1.0);
                return l;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.wp.xz;
                float dist = length(p);

                float minor = GridMask(p, _CellSize) * 0.55;
                float major = GridMask(p, _MajorSize);

                float3 col = _BaseColor.rgb;
                col += _GridColor.rgb * minor;
                col += _MajorColor.rgb * major * 0.9;

                // 中心柔光
                float glow = saturate(1.0 - dist / 7.0);
                col += _GlowCenter.rgb * glow * glow * 1.6;

                // 远处淡出到背景色
                float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, dist);
                col = lerp(float3(0.002, 0.003, 0.005), col, fade);

                // 轻微的高光带，增强“实验室地面”的反射感
                float sheen = pow(saturate(1.0 - abs(i.wp.y - 0.02)), 2.0);
                col += float3(0.02, 0.05, 0.06) * sheen * (1.0 - fade * 0.5);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
