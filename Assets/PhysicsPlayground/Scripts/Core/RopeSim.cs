using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhysicsPlayground
{
    [Serializable]
    public struct Spring
    {
        public int a;
        public int b;
        public float restLength;
        public float stiffness;
        public float damping;
        public bool broken;
    }

    public struct Obstacle
    {
        public Vector3 center;
        public float radius;
        public Obstacle(Vector3 c, float r) { center = c; radius = r; }
    }

    /// <summary>
    /// 质点-弹簧绳索。严格对应课堂讲义中的模型：胡克定律 F = -k(r - L)，
    /// 弹簧内阻尼 -c(v1 - v2)，重力 mg，空气阻力，地面反作用力/摩擦/缓冲。
    /// 使用定步长半隐式欧拉积分，由外部以 substep 调用 Step()。
    /// </summary>
    public class RopeSim
    {
        public int Count { get; private set; }
        public Vector3[] Pos;
        public Vector3[] Vel;
        public Vector3[] Force;
        public float[] InvMass;
        public bool[] Pinned;
        public Spring[] Springs;

        public Vector3 Gravity = new Vector3(0f, -9.81f, 0f);
        public float AirDrag = 0.06f;
        public float NodeRadius = 0.024f;
        public float GroundY = 0f;
        public float GroundStiffness = 520f;
        public float GroundAbsorption = 2.6f;
        public float GroundFriction = 0.55f;
        public bool SelfCollision = true;
        public float SelfCollisionStiffness = 0.55f;
        public Vector3 Wind;
        public float WindDrag = 0.22f;

        public int GrabbedNode = -1;
        public Vector3 GrabTarget;
        public float GrabStiffness = 5200f;
        public float GrabDamping = 26f;

        public Vector3 AnchorPos;
        public Vector3 AnchorVel;
        public bool AnchorKinematic = true;

        public Obstacle[] Obstacles = new Obstacle[0];

        /// <summary>粒子系统回传的流场采样器（世界坐标 -> 流速），实现粒子反推绳索。</summary>
        public Func<Vector3, Vector3> FlowSampler;
        public float FlowStrength = 1.6f;

        public float MaxStrain { get; private set; }
        public float MaxTension { get; private set; }
        public float EnergyKinetic { get; private set; }
        public float EnergySpring { get; private set; }
        public float EnergyGravity { get; private set; }

        private readonly List<List<int>> _chains = new List<List<int>>();

        public void Build(int count, float spacing, Vector3 origin)
        {
            Count = Mathf.Max(3, count);
            Pos = new Vector3[Count];
            Vel = new Vector3[Count];
            Force = new Vector3[Count];
            InvMass = new float[Count];
            Pinned = new bool[Count];
            Springs = new Spring[Count - 1];

            float mass = 0.05f;
            for (int i = 0; i < Count; i++)
            {
                Pos[i] = origin + new Vector3(i * spacing, 0f, 0f);
                Vel[i] = Vector3.zero;
                InvMass[i] = 1f / mass;
            }

            for (int i = 0; i < Count - 1; i++)
            {
                Springs[i] = new Spring
                {
                    a = i,
                    b = i + 1,
                    restLength = spacing,
                    stiffness = 6000f,
                    damping = 0.55f,
                    broken = false
                };
            }

            AnchorPos = origin;
            AnchorVel = Vector3.zero;
            GrabbedNode = -1;
        }

        public void SetSpringParams(float stiffness, float damping)
        {
            for (int i = 0; i < Springs.Length; i++)
            {
                Springs[i].stiffness = stiffness;
                Springs[i].damping = damping;
            }
        }

        public void SetSpacing(float spacing)
        {
            for (int i = 0; i < Springs.Length; i++)
            {
                Springs[i].restLength = spacing;
            }
        }

        public void CutSpring(int index)
        {
            if (index >= 0 && index < Springs.Length) Springs[index].broken = true;
        }

        public void CutAll()
        {
            for (int i = 0; i < Springs.Length; i++) Springs[i].broken = true;
        }

        public bool IsIntact()
        {
            for (int i = 0; i < Springs.Length; i++)
                if (!Springs[i].broken) return false;
            return true;
        }

        public int CutCount()
        {
            int n = 0;
            for (int i = 0; i < Springs.Length; i++) if (Springs[i].broken) n++;
            return n;
        }

        public void Reset()
        {
            Vector3 origin = AnchorPos;
            float spacing = Springs.Length > 0 ? Springs[0].restLength : 0.05f;
            for (int i = 0; i < Count; i++)
            {
                Pos[i] = origin + new Vector3(i * spacing, 0f, 0f);
                Vel[i] = Vector3.zero;
            }
            for (int i = 0; i < Springs.Length; i++)
            {
                Springs[i].broken = false;
                Springs[i].restLength = spacing;
            }
            AnchorVel = Vector3.zero;
            GrabbedNode = -1;
            FlowSampler = null;
        }

        public void Step(float h)
        {
            int n = Count;
            for (int i = 0; i < n; i++) Force[i] = Vector3.zero;

            // 1. 弹簧力 + 弹簧内阻尼
            for (int s = 0; s < Springs.Length; s++)
            {
                if (Springs[s].broken) continue;
                int a = Springs[s].a;
                int b = Springs[s].b;
                Vector3 d = Pos[a] - Pos[b];
                float r = d.magnitude;
                if (r < 1e-6f) continue;
                float stretch = r - Springs[s].restLength;
                Vector3 dir = d / r;
                Vector3 f = dir * (-Springs[s].stiffness * stretch);
                f += -(Vel[a] - Vel[b]) * Springs[s].damping;
                Force[a] += f;
                Force[b] -= f;
            }

            // 2. 重力、空气阻力、风场、粒子流场
            for (int i = 0; i < n; i++)
            {
                float m = 1f / InvMass[i];
                Force[i] += Gravity * m;
                Force[i] += -Vel[i] * AirDrag;
                Vector3 w = Wind;
                if (FlowSampler != null)
                {
                    Vector3 flow = FlowSampler(Pos[i]);
                    w += flow * FlowStrength;
                }
                Force[i] += (w - Vel[i]) * WindDrag;
            }

            // 3. 手抓取的虚拟弹簧
            if (GrabbedNode >= 0 && GrabbedNode < n)
            {
                int g = GrabbedNode;
                Vector3 f = (GrabTarget - Pos[g]) * GrabStiffness - Vel[g] * GrabDamping;
                Force[g] += f;
            }

            // 4. 地面：反作用力 + 缓冲 + 摩擦
            for (int i = 0; i < n; i++)
            {
                float pen = (GroundY + NodeRadius) - Pos[i].y;
                if (pen > 0f)
                {
                    Force[i] += Vector3.up * (pen * GroundStiffness);
                    if (Vel[i].y < 0f)
                        Force[i] += Vector3.up * (-Vel[i].y * GroundAbsorption);
                    Vector3 tangent = new Vector3(Vel[i].x, 0f, Vel[i].z);
                    Force[i] += -tangent * GroundFriction;
                }
            }

            // 5. 球体障碍物
            if (Obstacles != null)
            {
                for (int o = 0; o < Obstacles.Length; o++)
                {
                    Obstacle ob = Obstacles[o];
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 d = Pos[i] - ob.center;
                        float dist = d.magnitude;
                        float minDist = ob.radius + NodeRadius;
                        if (dist < minDist && dist > 1e-5f)
                        {
                            Vector3 nrm = d / dist;
                            Force[i] += nrm * ((minDist - dist) * 2600f);
                            float vn = Vector3.Dot(Vel[i], nrm);
                            if (vn < 0f) Force[i] += -nrm * (vn * 8f);
                        }
                    }
                }
            }

            // 6. 半隐式欧拉积分
            for (int i = 0; i < n; i++)
            {
                if (InvMass[i] <= 0f) continue;
                Vel[i] += Force[i] * (InvMass[i] * h);
                Pos[i] += Vel[i] * h;
            }

            // 7. 位置级接触修正（防止穿透与抖动）
            for (int i = 0; i < n; i++)
            {
                if (Pos[i].y < GroundY + NodeRadius)
                {
                    Pos[i].y = GroundY + NodeRadius;
                    if (Vel[i].y < 0f) Vel[i].y = -Vel[i].y * 0.12f;
                    Vel[i].x *= 0.86f;
                    Vel[i].z *= 0.86f;
                }
            }

            if (Obstacles != null)
            {
                for (int o = 0; o < Obstacles.Length; o++)
                {
                    Obstacle ob = Obstacles[o];
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 d = Pos[i] - ob.center;
                        float dist = d.magnitude;
                        float minDist = ob.radius + NodeRadius;
                        if (dist < minDist && dist > 1e-5f)
                        {
                            Vector3 nrm = d / dist;
                            Pos[i] = ob.center + nrm * minDist;
                            float vn = Vector3.Dot(Vel[i], nrm);
                            if (vn < 0f) Vel[i] -= nrm * (vn * 1.15f);
                        }
                    }
                }
            }

            // 8. 自碰撞（非相邻质点）
            if (SelfCollision)
            {
                float minDist = NodeRadius * 2f;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 2; j < n; j++)
                    {
                        Vector3 d = Pos[j] - Pos[i];
                        float distSq = d.sqrMagnitude;
                        if (distSq < minDist * minDist && distSq > 1e-8f)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            Vector3 nrm = d / dist;
                            float push = (minDist - dist) * 0.5f * SelfCollisionStiffness;
                            Pos[i] -= nrm * push;
                            Pos[j] += nrm * push;
                            float rel = Vector3.Dot(Vel[j] - Vel[i], nrm);
                            if (rel < 0f)
                            {
                                Vector3 impulse = nrm * (rel * 0.25f);
                                Vel[i] += impulse;
                                Vel[j] -= impulse;
                            }
                        }
                    }
                }
            }

            // 9. 固定端（运动学锚点）
            if (AnchorKinematic)
            {
                Pos[0] = AnchorPos;
                Vel[0] = AnchorVel;
            }

            ComputeStats();
        }

        private void ComputeStats()
        {
            MaxStrain = 0f;
            MaxTension = 0f;
            for (int s = 0; s < Springs.Length; s++)
            {
                if (Springs[s].broken) continue;
                int a = Springs[s].a;
                int b = Springs[s].b;
                float r = (Pos[a] - Pos[b]).magnitude;
                float strain = Mathf.Abs(r - Springs[s].restLength) / Mathf.Max(1e-4f, Springs[s].restLength);
                if (strain > MaxStrain) MaxStrain = strain;
                float tension = Mathf.Abs(r - Springs[s].restLength) * Springs[s].stiffness;
                if (tension > MaxTension) MaxTension = tension;
            }

            float ke = 0f, pe = 0f, pg = 0f;
            for (int i = 0; i < Count; i++)
            {
                float m = 1f / InvMass[i];
                ke += 0.5f * m * Vel[i].sqrMagnitude;
                pg += m * (-Gravity.y) * Mathf.Max(0f, Pos[i].y - GroundY);
            }
            for (int s = 0; s < Springs.Length; s++)
            {
                if (Springs[s].broken) continue;
                int a = Springs[s].a;
                int b = Springs[s].b;
                float r = (Pos[a] - Pos[b]).magnitude;
                float x = r - Springs[s].restLength;
                pe += 0.5f * Springs[s].stiffness * x * x;
            }
            EnergyKinetic = ke;
            EnergySpring = pe;
            EnergyGravity = pg;
        }

        /// <summary>按断点把绳索拆成若干连续段，供管状网格渲染使用。</summary>
        public List<List<int>> BuildChains()
        {
            _chains.Clear();
            List<int> current = new List<int>();
            current.Add(0);
            for (int s = 0; s < Springs.Length; s++)
            {
                if (Springs[s].broken)
                {
                    if (current.Count > 1) _chains.Add(current);
                    current = new List<int>();
                    current.Add(s + 1);
                }
                else
                {
                    current.Add(s + 1);
                }
            }
            if (current.Count > 1) _chains.Add(current);
            return _chains;
        }

        /// <summary>节点应变，用于张力着色。</summary>
        public float NodeStrain(int node)
        {
            float max = 0f;
            int s0 = node - 1;
            int s1 = node;
            for (int s = s0; s <= s1; s++)
            {
                if (s < 0 || s >= Springs.Length) continue;
                if (Springs[s].broken) continue;
                float r = (Pos[Springs[s].a] - Pos[Springs[s].b]).magnitude;
                float strain = Mathf.Abs(r - Springs[s].restLength) / Mathf.Max(1e-4f, Springs[s].restLength);
                if (strain > max) max = strain;
            }
            return max;
        }
    }
}