Shader "PhysicsPlayground/ParticleGPU"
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
            #pragma target 4.5
            #include "UnityCG.cginc"

            struct Particle
            {
                float3 pos;
                float3 vel;
                float life;
                float maxLife;
                float size;
                float seed;
                float3 color;
                float pad;
            };

            StructuredBuffer<Particle> _Particles;
            float4 _CamRight;
            float4 _CamUp;
            float _Intensity;
            float _Softness;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 col : COLOR;
                float alive : TEXCOORD1;
            };

            v2f vert (appdata v, uint id : SV_InstanceID)
            {
                Particle p = _Particles[id];
                v2f o;
                if (p.life <= 0.0)
                {
                    o.pos = float4(2, 2, 2, 1);
                    o.uv = float2(0, 0);
                    o.col = float4(0, 0, 0, 0);
                    o.alive = 0;
                    return o;
                }

                float3 wp = p.pos + (_CamRight.xyz * v.vertex.x + _CamUp.xyz * v.vertex.y) * p.size;
                o.pos = UnityWorldToClipPos(wp);
                o.uv = v.uv;

                float t = saturate(p.life / max(p.maxLife, 0.001));
                float speed = length(p.vel);
                float3 col = p.color;
                col = lerp(col, float3(1.0, 0.96, 0.88), saturate(speed * 0.015));
                o.col = float4(col, t);
                o.alive = 1;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                if (i.alive < 0.5) discard;
                float2 d = i.uv * 2.0 - 1.0;
                float r2 = dot(d, d);
                float a = saturate(1.0 - r2);
                a = pow(a, _Softness);
                float2 core = i.uv * 2.0 - 1.0;
                float hot = pow(saturate(1.0 - dot(core, core) * 2.4), 3.0);
                float3 c = i.col.rgb * (a * 0.32 + hot * 0.5) * i.col.a * _Intensity;
                return float4(c, 1.0);
            }
            ENDCG
        }
    }
}


