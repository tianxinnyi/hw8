Shader "PhysicsPlayground/Surface"
{
    Properties
    {
        _Color ("颜色", Color) = (0.2, 0.25, 0.3, 1)
        _EmissionColor ("自发光", Color) = (0, 0, 0, 1)
        _Glossiness ("高光强度", Range(0, 1)) = 0.4
        _Metallic ("金属度", Range(0, 1)) = 0.1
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

            float4 _Color;
            float4 _EmissionColor;
            float _Glossiness;
            float _Metallic;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 n : TEXCOORD0;
                float3 wp : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 N = normalize(i.n);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 H = normalize(L + V);

                float diff = saturate(dot(N, L));
                float spec = pow(saturate(dot(N, H)), 42.0) * _Glossiness;
                float rim = pow(1.0 - saturate(dot(N, V)), 3.0) * 0.18;

                float3 ambient = _Color.rgb * 0.22;
                float3 col = ambient + _Color.rgb * (0.25 + 0.9 * diff) + spec * 0.9;
                col += rim * float3(0.4, 0.85, 1.0);
                col += _EmissionColor.rgb;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}