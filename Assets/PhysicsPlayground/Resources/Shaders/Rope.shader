Shader "PhysicsPlayground/Rope"
{
    Properties
    {
        _Glow ("张力辉光强度", Float) = 1.55
        _RimColor ("边缘光颜色", Color) = (0.42, 0.85, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            float _Glow;
            float4 _RimColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 n : TEXCOORD0;
                float3 wp : TEXCOORD1;
                float4 c : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.c = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 N = normalize(i.n);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float diff = saturate(dot(N, L));
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float rim = pow(1.0 - saturate(dot(N, V)), 2.6);

                float3 base = i.c.rgb * (0.32 + 0.92 * diff);
                base += rim * 0.20 * _RimColor.rgb;
                float3 emis = i.c.rgb * i.c.a * _Glow;
                return fixed4(base + emis, 1.0);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}