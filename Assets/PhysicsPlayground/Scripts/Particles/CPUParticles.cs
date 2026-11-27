using System.Collections.Generic;
using UnityEngine;

namespace PhysicsPlayground
{
    /// <summary>
    /// CPU 粒子后备实现：当显卡/驱动不支持 Compute Shader 或用户手动关闭 GPU 时使用。
    /// 物理规则与 GPU 版本保持一致；渲染把粒子拼成一张动态网格（每粒子一个四边形）。
    /// </summary>
    public class CPUParticles : IParticleBackend
    {
        private readonly ParticleSettings _settings;
        private int _capacity;
        private Vector3[] _pos;
        private Vector3[] _vel;
        private float[] _life;
        private float[] _maxLife;
        private float[] _size;
        private Color[] _color;

        private int _emitted;
        private int _cursor;
        private float _emitBudget;
        private float _time;

        private Vector4[] _flow = new Vector4[0];

        private Mesh _mesh;
        private Material _material;
        private readonly List<Vector3> _verts = new List<Vector3>(8192);
        private readonly List<Color> _colors = new List<Color>(8192);
        private readonly List<Vector2> _uvs = new List<Vector2>(8192);
        private readonly List<int> _tris = new List<int>(12288);

        public ParticleSettings Settings => _settings;
        public int ActiveCount => Mathf.Min(_emitted, _capacity);
        public bool IsGpu => false;

        public CPUParticles(ParticleSettings settings)
        {
            _settings = settings;
            _capacity = Mathf.Clamp(settings.Capacity, 1024, 20000);
            _pos = new Vector3[_capacity];
            _vel = new Vector3[_capacity];
            _life = new float[_capacity];
            _maxLife = new float[_capacity];
            _size = new float[_capacity];
            _color = new Color[_capacity];

            Shader shader = Resources.Load<Shader>("Shaders/ParticleCPU");
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetFloat("_Intensity", 0.85f);
            _mesh = new Mesh { name = "CPUParticles" };
            _mesh.MarkDynamic();
        }

        public void Reset()
        {
            for (int i = 0; i < _capacity; i++) { _life[i] = 0f; _vel[i] = Vector3.zero; }
            _emitted = 0;
            _cursor = 0;
            _emitBudget = 0f;
            _time = 0f;
        }

        public void Step(float dt, RopeSim rope)
        {
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);
            _time += dt;

            _emitBudget += _settings.EmissionRate * dt;
            int emitCount = Mathf.FloorToInt(_emitBudget);
            if (emitCount > 0)
            {
                _emitBudget -= emitCount;
                emitCount = Mathf.Min(emitCount, _capacity);
                for (int k = 0; k < emitCount; k++)
                {
                    EmitOne(_cursor);
                    _cursor = (_cursor + 1) % _capacity;
                }
                _emitted = Mathf.Min(_capacity, _emitted + emitCount);
            }

            // 绳子节点附近粒子的平均速度（粒子 -> 绳子）
            if (rope != null && _settings.RopeCoupling)
            {
                if (_flow.Length != rope.Count) _flow = new Vector4[rope.Count];
                int stride = Mathf.Max(1, ActiveCount / 1024);
                for (int n = 0; n < rope.Count; n++)
                {
                    Vector3 rp = rope.Pos[n];
                    Vector3 sum = Vector3.zero;
                    int count = 0;
                    for (int i = 0; i < ActiveCount; i += stride)
                    {
                        if (_life[i] <= 0f) continue;
                        if ((_pos[i] - rp).sqrMagnitude < _settings.RopeRadius * _settings.RopeRadius)
                        {
                            sum += _vel[i];
                            count++;
                        }
                    }
                    _flow[n] = count > 0
                        ? new Vector4(sum.x / count, sum.y / count, sum.z / count, count)
                        : Vector4.zero;
                }
            }

            Integrate(dt, rope);
        }

        private void EmitOne(int idx)
        {
            Vector3 dir = _settings.EmitterDir.normalized;
            Vector3 up = Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(up, dir).normalized;
            Vector3 realUp = Vector3.Cross(dir, right);

            float cosCone = Mathf.Cos(_settings.Cone * Mathf.Deg2Rad);
            float cosTheta = Random.Range(cosCone, 1f);
            float sinTheta = Mathf.Sqrt(Mathf.Max(0f, 1f - cosTheta * cosTheta));
            float phi = Random.value * Mathf.PI * 2f;
            Vector3 spawnDir = (dir * cosTheta + (right * Mathf.Cos(phi) + realUp * Mathf.Sin(phi)) * sinTheta).normalized;

            _pos[idx] = _settings.EmitterPos + spawnDir * 0.02f;
            _vel[idx] = spawnDir * Random.Range(_settings.SpeedMin, _settings.SpeedMax);
            _maxLife[idx] = Random.Range(_settings.LifeMin, _settings.LifeMax);
            _life[idx] = _maxLife[idx];
            _size[idx] = Random.Range(_settings.SizeMin, _settings.SizeMax);
            _color[idx] = Color.Lerp(_settings.ColorA, _settings.ColorB, Random.value);
        }

        private void Integrate(float dt, RopeSim rope)
        {
            Vector3 mouse = _settings.MousePos;
            float mouseR2 = _settings.AttractRadius * _settings.AttractRadius;
            int active = ActiveCount;
            bool coupling = rope != null && _settings.RopeCoupling && _flow.Length > 0;

            for (int i = 0; i < active; i++)
            {
                if (_life[i] <= 0f) continue;
                Vector3 p = _pos[i];
                Vector3 v = _vel[i];
                Vector3 acc = _settings.Gravity + _settings.Wind;

                // 伪旋度噪声：用三组不同频率的正弦近似湍流
                float t = _time * _settings.NoiseSpeed;
                float s = _settings.NoiseScale;
                acc += new Vector3(
                    Mathf.Sin(p.y * s * 3.1f + t * 1.7f) * Mathf.Cos(p.z * s * 2.3f - t * 1.1f),
                    Mathf.Sin(p.z * s * 2.7f + t * 1.3f) * Mathf.Cos(p.x * s * 3.3f + t * 0.9f),
                    Mathf.Sin(p.x * s * 2.9f - t * 1.5f) * Mathf.Cos(p.y * s * 2.1f + t * 1.2f)
                ) * _settings.Turbulence;

                Vector3 toMouse = mouse - p;
                float mouseDist2 = toMouse.sqrMagnitude;
                if (mouseDist2 < mouseR2 && mouseDist2 > 1e-6f)
                {
                    float falloff = 1f - Mathf.Sqrt(mouseDist2) / _settings.AttractRadius;
                    acc += toMouse.normalized * (_settings.AttractStrength * falloff * falloff);
                }

                Vector3 toVortex = p - _settings.VortexCenter;
                float vd = toVortex.magnitude;
                if (vd < _settings.VortexRadius && vd > 1e-4f)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up, toVortex / vd);
                    float falloff = 1f - vd / _settings.VortexRadius;
                    acc += tangent * (_settings.VortexStrength * falloff);
                    acc.y += _settings.VortexStrength * 0.12f * falloff;
                }

                if (coupling)
                {
                    // 绳索尾流：取最近节点的平均流速
                    int nearest = 0;
                    float best = float.MaxValue;
                    for (int n = 0; n < rope.Count; n += 2)
                    {
                        float d = (rope.Pos[n] - p).sqrMagnitude;
                        if (d < best) { best = d; nearest = n; }
                    }
                    if (best < _settings.RopeRadius * _settings.RopeRadius)
                    {
                        Vector3 rv = rope.Vel[nearest];
                        float falloff = 1f - Mathf.Sqrt(best) / _settings.RopeRadius;
                        acc += (rv - v) * (_settings.RopePush * falloff * falloff);
                    }
                }

                acc -= v * _settings.Drag;
                v += acc * dt;
                p += v * dt;
                _life[i] -= dt;

                if (p.y < _settings.GroundY)
                {
                    p.y = _settings.GroundY;
                    if (v.y < 0f) v.y = -v.y * _settings.Bounce;
                    v.x *= 1f - _settings.GroundFriction;
                    v.z *= 1f - _settings.GroundFriction;
                    _life[i] -= dt * 0.6f;
                }
                if (p.y < _settings.KillBelow) _life[i] = 0f;

                _pos[i] = p;
                _vel[i] = v;
            }
        }

        public Vector3 SampleFlow(Vector3 p, RopeSim rope)
        {
            if (rope == null || _flow.Length == 0) return Vector3.zero;
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _flow.Length && i < rope.Count; i++)
            {
                float d = (rope.Pos[i] - p).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best < 0) return Vector3.zero;
            Vector4 f = _flow[best];
            float amount = Mathf.Clamp01(f.w / 8f);
            return new Vector3(f.x, f.y, f.z) * amount;
        }

        public void Render(Camera cam)
        {
            int active = ActiveCount;
            if (active <= 0) return;

            Vector3 right = cam.transform.right;
            Vector3 up = cam.transform.up;
            _verts.Clear();
            _colors.Clear();
            _uvs.Clear();
            _tris.Clear();

            for (int i = 0; i < active; i++)
            {
                if (_life[i] <= 0f) continue;
                float t = Mathf.Clamp01(_life[i] / Mathf.Max(0.001f, _maxLife[i]));
                Color c = _color[i];
                float speed = _vel[i].magnitude;
                c = Color.Lerp(c, new Color(1f, 0.96f, 0.88f), Mathf.Clamp01(speed * 0.015f));
                c.a = t;

                Vector3 p = _pos[i];
                float s = _size[i] * 0.5f;
                Vector3 r = right * s;
                Vector3 u = up * s;

                int b = _verts.Count;
                _verts.Add(p - r - u);
                _verts.Add(p + r - u);
                _verts.Add(p + r + u);
                _verts.Add(p - r + u);
                _colors.Add(c); _colors.Add(c); _colors.Add(c); _colors.Add(c);
                _uvs.Add(new Vector2(0f, 0f));
                _uvs.Add(new Vector2(1f, 0f));
                _uvs.Add(new Vector2(1f, 1f));
                _uvs.Add(new Vector2(0f, 1f));
                _tris.Add(b); _tris.Add(b + 2); _tris.Add(b + 1);
                _tris.Add(b); _tris.Add(b + 3); _tris.Add(b + 2);
            }

            if (_verts.Count == 0) return;
            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();

            Graphics.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, cam, 0, null, false, false);
        }

        public void Dispose()
        {
            if (_material != null) Object.Destroy(_material);
            if (_mesh != null) Object.Destroy(_mesh);
            _material = null;
            _mesh = null;
        }
    }
}
