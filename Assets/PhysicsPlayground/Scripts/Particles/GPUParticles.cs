using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhysicsPlayground
{
    public enum ParticlePreset
    {
        Flame,
        Fountain,
        Nebula,
        Fireworks,
        Waterfall
    }

    [Serializable]
    public class ParticleSettings
    {
        public ParticlePreset Preset = ParticlePreset.Flame;
        public int Capacity = 120000;
        public float EmissionRate = 9000f;

        public Vector3 EmitterPos = new Vector3(0f, 0.15f, 0f);
        public Vector3 EmitterDir = new Vector3(0f, 1f, 0f);
        public float Cone = 18f;
        public float SpeedMin = 0.6f;
        public float SpeedMax = 2.4f;
        public float LifeMin = 1.2f;
        public float LifeMax = 2.2f;
        public float SizeMin = 0.035f;
        public float SizeMax = 0.085f;
        public Color ColorA = new Color(1f, 0.55f, 0.18f);
        public Color ColorB = new Color(1f, 0.18f, 0.10f);

        public Vector3 Gravity = new Vector3(0f, -1.15f, 0f);
        public Vector3 Wind = new Vector3(0.12f, 0.25f, 0f);
        public float Drag = 0.42f;
        public float Turbulence = 1.35f;
        public float NoiseScale = 0.55f;
        public float NoiseSpeed = 0.35f;

        public Vector3 MousePos;
        public float AttractStrength = 0f;
        public float AttractRadius = 2.4f;

        public Vector3 VortexCenter = new Vector3(0f, 1.4f, 0f);
        public float VortexStrength = 0f;
        public float VortexRadius = 3.2f;

        public float GroundY = 0f;
        public float Bounce = 0.22f;
        public float GroundFriction = 0.06f;
        public float KillBelow = -0.6f;

        public bool RopeCoupling = true;
        public float RopeRadius = 0.55f;
        public float RopePush = 2.4f;
        public float RopeFlowStrength = 1.2f;

        public bool Gpu = true;

        public ParticleSettings Clone()
        {
            return (ParticleSettings)MemberwiseClone();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct GpuParticle
    {
        public Vector3 pos;
        public Vector3 vel;
        public float life;
        public float maxLife;
        public float size;
        public float seed;
        public Vector3 color;
        public float pad;
    }

    /// <summary>GPU 粒子：Compute Shader 模拟 + DrawMeshInstancedIndirect 渲染。</summary>
    public class GPUParticles : IDisposable, IParticleBackend
    {
        public const int Stride = 56;

        private ComputeShader _cs;
        private int _kEmit, _kSimulate, _kRopeDrag;

        private ComputeBuffer _particles;
        private ComputeBuffer _args;
        private ComputeBuffer _ropePos;
        private ComputeBuffer _ropeVel;
        private ComputeBuffer _ropeFlow;

        private Material _material;
        private Mesh _quad;

        private int _capacity;
        private int _emitted;
        private uint _cursor;
        private float _emitBudget;
        private float _time;
        private uint _frame;

        private int _ropeNodes;
        private bool _readbackPending;
        private Vector4[] _flowCpu = new Vector4[0];
        private readonly List<AsyncGPUReadbackRequest> _pending = new List<AsyncGPUReadbackRequest>();

        public ParticleSettings Settings { get; private set; }
        public int ActiveCount => Mathf.Min(_emitted, _capacity);
        public bool IsGpu => true;
        public bool Ready { get; private set; }

        private static readonly int PID = Shader.PropertyToID("_Particles");
        private static readonly int RopePosID = Shader.PropertyToID("_RopePos");
        private static readonly int RopeVelID = Shader.PropertyToID("_RopeVel");
        private static readonly int RopeFlowID = Shader.PropertyToID("_RopeFlow");

        public GPUParticles(ParticleSettings settings)
        {
            Settings = settings;
            _capacity = Mathf.Clamp(settings.Capacity, 4096, 400000);

            _cs = Resources.Load<ComputeShader>("Shaders/ParticleCompute");
            if (_cs == null)
            {
                Debug.LogError("找不到 Compute Shader: Resources/Shaders/ParticleCompute");
                return;
            }

            _kEmit = _cs.FindKernel("Emit");
            _kSimulate = _cs.FindKernel("Simulate");
            _kRopeDrag = _cs.FindKernel("RopeDrag");

            _particles = new ComputeBuffer(_capacity, Stride, ComputeBufferType.Structured);
            var init = new GpuParticle[_capacity];
            _particles.SetData(init);

            _args = new ComputeBuffer(5, sizeof(uint), ComputeBufferType.IndirectArguments);
            _args.SetData(new uint[] { 6, 0, 0, 0, 0 });

            _ropePos = new ComputeBuffer(256, 16);
            _ropeVel = new ComputeBuffer(256, 16);
            _ropeFlow = new ComputeBuffer(256, 16);

            Shader shader = Resources.Load<Shader>("Shaders/ParticleGPU");
            if (shader == null)
            {
                Debug.LogError("找不到着色器: Resources/Shaders/ParticleGPU");
                return;
            }
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _material.enableInstancing = true;
            _quad = BuildQuad();

            Ready = true;
        }

        public void Reset()
        {
            if (!Ready) return;
            _emitted = 0;
            _cursor = 0;
            _emitBudget = 0f;
            _time = 0f;
            var init = new GpuParticle[_capacity];
            _particles.SetData(init);
        }

        public void ConfigureEmitter(ParticlePreset preset)
        {
            Settings.Preset = preset;
            switch (preset)
            {
                case ParticlePreset.Flame:
                    Settings.EmitterPos = new Vector3(0f, 0.1f, 0f);
                    Settings.EmitterDir = new Vector3(0f, 1f, 0f);
                    Settings.Cone = 16f;
                    Settings.SpeedMin = 0.5f; Settings.SpeedMax = 2.0f;
                    Settings.LifeMin = 1.0f; Settings.LifeMax = 1.9f;
                    Settings.SizeMin = 0.05f; Settings.SizeMax = 0.10f;
                    Settings.ColorA = new Color(1f, 0.62f, 0.20f);
                    Settings.ColorB = new Color(1f, 0.16f, 0.08f);
                    Settings.Gravity = new Vector3(0f, 1.25f, 0f);
                    Settings.Wind = new Vector3(0f, 0f, 0f);
                    Settings.Drag = 1.1f;
                    Settings.Turbulence = 1.0f;
                    Settings.EmissionRate = 12000f;
                    break;
                case ParticlePreset.Fountain:
                    Settings.EmitterPos = new Vector3(0f, 0.1f, 0f);
                    Settings.EmitterDir = new Vector3(0f, 1f, 0f);
                    Settings.Cone = 28f;
                    Settings.SpeedMin = 4.5f; Settings.SpeedMax = 6.2f;
                    Settings.LifeMin = 2.4f; Settings.LifeMax = 3.4f;
                    Settings.SizeMin = 0.025f; Settings.SizeMax = 0.055f;
                    Settings.ColorA = new Color(0.35f, 0.85f, 1f);
                    Settings.ColorB = new Color(0.55f, 0.45f, 1f);
                    Settings.Gravity = new Vector3(0f, -9.2f, 0f);
                    Settings.Wind = new Vector3(0.6f, 0f, 0.2f);
                    Settings.Drag = 0.06f;
                    Settings.Turbulence = 0.4f;
                    Settings.EmissionRate = 7000f;
                    break;
                case ParticlePreset.Nebula:
                    Settings.EmitterPos = new Vector3(0f, 1.6f, 0f);
                    Settings.EmitterDir = new Vector3(0.4f, 0.9f, 0.2f);
                    Settings.Cone = 78f;
                    Settings.SpeedMin = 0.15f; Settings.SpeedMax = 0.9f;
                    Settings.LifeMin = 3.2f; Settings.LifeMax = 6.5f;
                    Settings.SizeMin = 0.04f; Settings.SizeMax = 0.12f;
                    Settings.ColorA = new Color(0.55f, 0.35f, 1f);
                    Settings.ColorB = new Color(0.2f, 0.95f, 0.85f);
                    Settings.Gravity = new Vector3(0f, 0.03f, 0f);
                    Settings.Wind = new Vector3(0.1f, 0.05f, 0f);
                    Settings.Drag = 0.18f;
                    Settings.Turbulence = 0.9f;
                    Settings.EmissionRate = 5000f;
                    break;
                case ParticlePreset.Fireworks:
                    Settings.EmitterPos = new Vector3(0f, 0.2f, 0f);
                    Settings.EmitterDir = new Vector3(0f, 1f, 0f);
                    Settings.Cone = 55f;
                    Settings.SpeedMin = 6f; Settings.SpeedMax = 10f;
                    Settings.LifeMin = 1.4f; Settings.LifeMax = 2.6f;
                    Settings.SizeMin = 0.03f; Settings.SizeMax = 0.07f;
                    Settings.ColorA = new Color(1f, 0.85f, 0.35f);
                    Settings.ColorB = new Color(1f, 0.2f, 0.55f);
                    Settings.Gravity = new Vector3(0f, -6.5f, 0f);
                    Settings.Wind = new Vector3(0f, 0f, 0f);
                    Settings.Drag = 0.12f;
                    Settings.Turbulence = 0.5f;
                    Settings.EmissionRate = 6500f;
                    break;
                case ParticlePreset.Waterfall:
                    Settings.EmitterPos = new Vector3(-1.6f, 3.6f, 0f);
                    Settings.EmitterDir = new Vector3(0.6f, 0.15f, 0f);
                    Settings.Cone = 12f;
                    Settings.SpeedMin = 1.8f; Settings.SpeedMax = 2.6f;
                    Settings.LifeMin = 2.2f; Settings.LifeMax = 3.2f;
                    Settings.SizeMin = 0.02f; Settings.SizeMax = 0.05f;
                    Settings.ColorA = new Color(0.4f, 0.9f, 1f);
                    Settings.ColorB = new Color(0.2f, 0.5f, 1f);
                    Settings.Gravity = new Vector3(0f, -6.0f, 0f);
                    Settings.Wind = new Vector3(0.5f, 0f, 0f);
                    Settings.Drag = 0.1f;
                    Settings.Turbulence = 0.6f;
                    Settings.EmissionRate = 10000f;
                    break;
            }
        }

        public void Step(float dt, RopeSim rope)
        {
            if (!Ready || dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);
            _time += dt;
            _frame++;

            if (rope != null && Settings.RopeCoupling)
            {
                UploadRope(rope);
            }

            _emitBudget += Settings.EmissionRate * dt;
            int emitCount = Mathf.FloorToInt(_emitBudget);
            if (emitCount > 0)
            {
                _emitBudget -= emitCount;
                emitCount = Mathf.Min(emitCount, _capacity);
                DispatchEmit(emitCount);
                _cursor = (uint)((_cursor + (uint)emitCount) % (uint)_capacity);
                _emitted = Mathf.Min(_capacity, _emitted + emitCount);
            }

            DispatchSimulate(dt);

            if (rope != null && Settings.RopeCoupling && _ropeNodes > 0)
            {
                DispatchRopeDrag();
            }
        }

        private void DispatchEmit(int count)
        {
            _cs.SetBuffer(_kEmit, PID, _particles);
            _cs.SetVector("_EmitterPos", Settings.EmitterPos);
            _cs.SetVector("_EmitterDir", Settings.EmitterDir.normalized);
            _cs.SetFloat("_Cone", Settings.Cone);
            _cs.SetFloat("_SpeedMin", Settings.SpeedMin);
            _cs.SetFloat("_SpeedMax", Settings.SpeedMax);
            _cs.SetFloat("_LifeMin", Settings.LifeMin);
            _cs.SetFloat("_LifeMax", Settings.LifeMax);
            _cs.SetFloat("_SizeMin", Settings.SizeMin);
            _cs.SetFloat("_SizeMax", Settings.SizeMax);
            _cs.SetVector("_EmitColorA", Settings.ColorA);
            _cs.SetVector("_EmitColorB", Settings.ColorB);
            _cs.SetInt("_EmitStart", (int)_cursor);
            _cs.SetInt("_EmitCount", count);
            _cs.SetInt("_Capacity", _capacity);
            _cs.SetInt("_FrameSeed", (int)(_frame * 7919u + 13u));
            _cs.Dispatch(_kEmit, Mathf.CeilToInt(count / 64f), 1, 1);
        }

        private void DispatchSimulate(float dt)
        {
            _cs.SetBuffer(_kSimulate, PID, _particles);
            _cs.SetFloat("_Dt", dt);
            _cs.SetVector("_Gravity", Settings.Gravity);
            _cs.SetVector("_Wind", Settings.Wind);
            _cs.SetFloat("_Drag", Settings.Drag);
            _cs.SetFloat("_Turbulence", Settings.Turbulence);
            _cs.SetFloat("_NoiseScale", Settings.NoiseScale);
            _cs.SetFloat("_NoiseSpeed", Settings.NoiseSpeed);
            _cs.SetFloat("_Time", _time);
            _cs.SetVector("_MousePos", Settings.MousePos);
            _cs.SetFloat("_AttractStrength", Settings.AttractStrength);
            _cs.SetFloat("_AttractRadius", Settings.AttractRadius);
            _cs.SetVector("_VortexCenter", Settings.VortexCenter);
            _cs.SetFloat("_VortexStrength", Settings.VortexStrength);
            _cs.SetFloat("_VortexRadius", Settings.VortexRadius);
            _cs.SetFloat("_GroundY", Settings.GroundY);
            _cs.SetFloat("_Bounce", Settings.Bounce);
            _cs.SetFloat("_GroundFriction", Settings.GroundFriction);
            _cs.SetFloat("_KillBelow", Settings.KillBelow);
            _cs.SetInt("_RopeCount", Settings.RopeCoupling ? _ropeNodes : 0);
            _cs.SetFloat("_RopeRadius", Settings.RopeRadius);
            _cs.SetFloat("_RopePush", Settings.RopePush);
            _cs.SetBuffer(_kSimulate, RopePosID, _ropePos);
            _cs.SetBuffer(_kSimulate, RopeVelID, _ropeVel);
            _cs.Dispatch(_kSimulate, Mathf.CeilToInt(_capacity / 64f), 1, 1);
        }

        private void DispatchRopeDrag()
        {
            _cs.SetBuffer(_kRopeDrag, PID, _particles);
            _cs.SetBuffer(_kRopeDrag, RopePosID, _ropePos);
            _cs.SetBuffer(_kRopeDrag, RopeFlowID, _ropeFlow);
            _cs.SetInt("_Capacity", _capacity);
            _cs.SetFloat("_RopeRadius", Settings.RopeRadius);
            _cs.SetInt("_RopeCount", _ropeNodes);
            _cs.Dispatch(_kRopeDrag, Mathf.CeilToInt(_ropeNodes / 64f), 1, 1);

            if (!_readbackPending)
            {
                _readbackPending = true;
                AsyncGPUReadback.Request(_ropeFlow, OnFlowReadback);
            }
        }

        private void OnFlowReadback(AsyncGPUReadbackRequest req)
        {
            _readbackPending = false;
            if (req.hasError || !Ready) return;
            var data = req.GetData<Vector4>();
            if (_flowCpu.Length != _ropeNodes) _flowCpu = new Vector4[_ropeNodes];
            for (int i = 0; i < _ropeNodes && i < data.Length; i++) _flowCpu[i] = data[i];
        }

        private void UploadRope(RopeSim rope)
        {
            int n = rope.Count;
            if (n <= 0) return;
            if (n > 256) n = 256;
            _ropeNodes = n;
            if (_ropePosCpu == null || _ropePosCpu.Length != n)
            {
                _ropePosCpu = new Vector4[n];
                _ropeVelCpu = new Vector4[n];
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 p = rope.Pos[i];
                Vector3 v = rope.Vel[i];
                _ropePosCpu[i] = new Vector4(p.x, p.y, p.z, 0f);
                _ropeVelCpu[i] = new Vector4(v.x, v.y, v.z, 0f);
            }
            _ropePos.SetData(_ropePosCpu);
            _ropeVel.SetData(_ropeVelCpu);
        }

        private Vector4[] _ropePosCpu;
        private Vector4[] _ropeVelCpu;

        public Vector3 SampleFlow(Vector3 p, RopeSim rope)
        {
            if (rope == null || _flowCpu == null || _flowCpu.Length == 0) return Vector3.zero;
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _flowCpu.Length && i < rope.Count; i++)
            {
                float d = (rope.Pos[i] - p).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            if (best < 0) return Vector3.zero;
            Vector4 f = _flowCpu[best];
            float amount = Mathf.Clamp01(f.w / 8f);
            if (amount <= 0.001f) return Vector3.zero;
            return new Vector3(f.x, f.y, f.z) * amount;
        }

        public string Diagnostics()
        {
            if (!Ready || _particles == null) return "GPU 未就绪";
            var sample = new GpuParticle[4];
            _particles.GetData(sample, 0, 0, 4);
            string mats = _material != null && _material.shader != null ? _material.shader.name : "无材质";
            return string.Format(
                "cap={0} emitted={1} drawn={2} shader={3} p0=({4:F2},{5:F2},{6:F2}) life={7:F2} size={8:F3} col=({9:F2},{10:F2},{11:F2})",
                _capacity, _emitted, ActiveCount, mats,
                sample[0].pos.x, sample[0].pos.y, sample[0].pos.z, sample[0].life, sample[0].size,
                sample[0].color.x, sample[0].color.y, sample[0].color.z);
        }

        public void Render(Camera cam)
        {
            if (!Ready) return;
            int count = ActiveCount;
            _args.SetData(new uint[] { 6, (uint)count, 0, 0, 0 });
            _material.SetBuffer(PID, _particles);
            _material.SetVector("_CamRight", cam.transform.right);
            _material.SetVector("_CamUp", cam.transform.up);
            _material.SetFloat("_Intensity", 0.85f);
            Graphics.DrawMeshInstancedIndirect(
                _quad, 0, _material,
                new Bounds(new Vector3(0f, 2f, 0f), new Vector3(48f, 24f, 48f)),
                _args, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false, 0, cam);
        }

        public void Dispose()
        {
            Ready = false;
            if (_particles != null) _particles.Release();
            if (_args != null) _args.Release();
            if (_ropePos != null) _ropePos.Release();
            if (_ropeVel != null) _ropeVel.Release();
            if (_ropeFlow != null) _ropeFlow.Release();
            if (_material != null) UnityEngine.Object.Destroy(_material);
            if (_quad != null) UnityEngine.Object.Destroy(_quad);
            _particles = null; _args = null; _ropePos = null; _ropeVel = null; _ropeFlow = null;
        }

        private static Mesh BuildQuad()
        {
            var m = new Mesh { name = "ParticleQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }
    }
}

