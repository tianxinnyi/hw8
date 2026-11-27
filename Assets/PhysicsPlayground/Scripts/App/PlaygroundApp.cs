using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace PhysicsPlayground
{
    public enum PlaygroundMode
    {
        Rope = 0,
        Particles = 1,
        Coupled = 2
    }

    /// <summary>
    /// 场景总装：搭建暗色实验室环境、绳索、粒子、UI 与交互，并驱动定步长模拟。
    /// 全部对象在运行时创建，因此任意场景（包括默认 SampleScene）直接 Play 即可。
    /// </summary>
    public class PlaygroundApp : MonoBehaviour
    {
        public static PlaygroundApp Instance { get; private set; }

        public PlaygroundMode Mode { get; private set; }
        public RopeSim Rope { get; private set; }
        public Camera Cam { get; private set; }
        public CameraRig Rig { get; private set; }
        public RopeRenderer RopeVisual { get; private set; }
        public RopeInteraction Interaction { get; private set; }
        public PlaygroundUI UI { get; private set; }
        public BloomEffect Bloom { get; private set; }
        public IParticleBackend Particles { get; private set; }
        public ParticleSettings ParticleCfg { get; private set; }

        // 绳索参数
        public int NodeCount { get; private set; } = 80;
        public float Stiffness { get; private set; } = 6000f;
        public float SpringDamping { get; private set; } = 0.55f;
        public float AirDrag { get; private set; } = 0.06f;
        public float GravityStrength { get; private set; } = 9.81f;
        public bool SelfCollision { get; private set; } = true;

        // 粒子参数
        public ParticlePreset CurrentPreset { get; private set; } = ParticlePreset.Flame;
        public int RopePresetIndex { get; private set; }
        public float ParticleSizeScale { get; private set; } = 1f;
        public float ParticleLifeScale { get; private set; } = 1f;
        public int AttractMode { get; private set; } = 1; // 0 关 / 1 吸引 / 2 排斥
        public bool Vortex { get; private set; }
        public bool UseGpu { get; private set; } = true;

        // 运行控制
        public bool Paused { get; private set; }
        public float TimeScale { get; private set; } = 1f;
        public float Fps { get; private set; }

        // 能量遥测（环形缓冲）
        public const int EnergyCapacity = 180;
        public readonly float[] EnergyK = new float[EnergyCapacity];
        public readonly float[] EnergyS = new float[EnergyCapacity];
        public readonly float[] EnergyG = new float[EnergyCapacity];
        public int EnergyCount { get; private set; }
        public int EnergyHead { get; private set; }

        private const float FixedStep = 1f / 600f;
        private float _accum;
        private bool _stepOnce;
        private bool _ready;

        private Material _ropeMat;
        private Material _shadowMat;
        private Material _floorMat;
        private Material _anchorMat;
        private Material _obstacleMat;
        private Material _ringMat;

        private Transform _anchorHandle;
        private LineRenderer _anchorRing;
        private readonly List<GameObject> _obstacleViews = new List<GameObject>();

        private float _fpsSmooth;
        private float _mouseWorldY = 1.5f;

        public int ParticleActive => Particles != null ? Particles.ActiveCount : 0;

        public string ParticleDiag()
        {
            if (Particles == null) return "无粒子后端";
            var gpu = Particles as GPUParticles;
            if (gpu != null) return gpu.Diagnostics();
            return "CPU 后端 active=" + Particles.ActiveCount;
        }
        public int CutCount => Rope != null ? Rope.CutCount() : 0;
        public float MaxTension => Rope != null ? Rope.MaxTension : 0f;
        public float MaxStrain => Rope != null ? Rope.MaxStrain : 0f;
        public int NodeTotal => Rope != null ? Rope.Count : 0;
        public bool SimPaused => Paused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<PlaygroundApp>() != null) return;
            var go = new GameObject("物理游乐场");
            go.AddComponent<PlaygroundApp>();
        }

        private void Start()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Application.targetFrameRate = 120;

            ParticleCfg = new ParticleSettings();
            ParticlePresets.Apply(ParticleCfg, CurrentPreset);

            BuildEnvironment();
            BuildRope();
            RebuildParticles();

            UI = PlaygroundUI.Create(this);
            SetMode(PlaygroundMode.Rope, true);
            _ready = true;
        }

        private void OnDestroy()
        {
            if (Particles != null) Particles.Dispose();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- 场景

        private void BuildEnvironment()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.11f, 0.15f, 0.19f);
            RenderSettings.fog = false;
            QualitySettings.shadowDistance = 32f;

            var camGo = new GameObject("主相机");
            camGo.transform.SetParent(transform, false);
            Cam = camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.012f, 0.017f, 0.024f);
            Cam.nearClipPlane = 0.05f;
            Cam.farClipPlane = 200f;
            Cam.allowHDR = true;
            Cam.allowMSAA = true;
            Rig = camGo.AddComponent<CameraRig>();
            Rig.Cam = Cam;
            Bloom = camGo.AddComponent<BloomEffect>();
            Bloom.Threshold = 1.0f;
            Bloom.Intensity = 0.55f;

            var sunGo = new GameObject("主光");
            sunGo.transform.SetParent(transform, false);
            sunGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;

            var fillA = new GameObject("冷色补光");
            fillA.transform.SetParent(transform, false);
            fillA.transform.position = new Vector3(-4.5f, 3.4f, -1.8f);
            var la = fillA.AddComponent<Light>();
            la.type = LightType.Point;
            la.color = new Color(0.2f, 0.9f, 1f);
            la.intensity = 3.2f;
            la.range = 14f;

            var fillB = new GameObject("暖色补光");
            fillB.transform.SetParent(transform, false);
            fillB.transform.position = new Vector3(4.2f, 2.2f, -2.4f);
            var lb = fillB.AddComponent<Light>();
            lb.type = LightType.Point;
            lb.color = new Color(1f, 0.3f, 0.6f);
            lb.intensity = 2.4f;
            lb.range = 12f;

            _floorMat = new Material(Resources.Load<Shader>("Shaders/Floor"));
            var floor = new GameObject("地面");
            floor.transform.SetParent(transform, false);
            var mf = floor.AddComponent<MeshFilter>();
            var mr = floor.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildFloorMesh(60f);
            mr.sharedMaterial = _floorMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            _ropeMat = new Material(Resources.Load<Shader>("Shaders/Rope"));
            _shadowMat = new Material(Resources.Load<Shader>("Shaders/RopeShadow"));
            _ringMat = new Material(Resources.Load<Shader>("Shaders/Line"));
            _anchorMat = CreateEmissiveMaterial(new Color(0.25f, 0.95f, 0.9f), 1.5f);
            _obstacleMat = CreateSurfaceMaterial(new Color(0.07f, 0.11f, 0.14f), 0.55f, 0.2f);

            var anchorGo = new GameObject("固定端");
            anchorGo.transform.SetParent(transform, false);
            _anchorHandle = anchorGo.transform;
            var anchorVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            anchorVisual.name = "锚点球";
            anchorVisual.transform.SetParent(anchorGo.transform, false);
            anchorVisual.transform.localScale = Vector3.one * 0.17f;
            anchorVisual.GetComponent<MeshRenderer>().sharedMaterial = _anchorMat;
            Destroy(anchorVisual.GetComponent<Collider>());

            var ringGo = new GameObject("锚点环");
            ringGo.transform.SetParent(anchorGo.transform, false);
            _anchorRing = ringGo.AddComponent<LineRenderer>();
            _anchorRing.useWorldSpace = false;
            _anchorRing.loop = true;
            _anchorRing.widthMultiplier = 0.012f;
            _anchorRing.positionCount = 48;
            _anchorRing.material = _ringMat;
            _anchorRing.startColor = new Color(0.25f, 0.95f, 0.9f, 0.75f);
            _anchorRing.endColor = new Color(0.25f, 0.95f, 0.9f, 0.2f);
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * Mathf.PI * 2f;
                _anchorRing.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.26f, 0f, Mathf.Sin(a) * 0.26f));
            }
            _anchorRing.useWorldSpace = false;
            ringGo.transform.localRotation = Quaternion.identity;

            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("事件系统");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        private static Mesh BuildFloorMesh(float half)
        {
            var m = new Mesh { name = "Floor" };
            m.vertices = new[]
            {
                new Vector3(-half, 0f, -half),
                new Vector3(half, 0f, -half),
                new Vector3(half, 0f, half),
                new Vector3(-half, 0f, half)
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        private static Material CreateSurfaceMaterial(Color color, float smoothness, float metallic)
        {
            var shader = Resources.Load<Shader>("Shaders/Surface");
            var m = new Material(shader);
            m.SetColor("_Color", color);
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static Material CreateEmissiveMaterial(Color color, float intensity)
        {
            var m = CreateSurfaceMaterial(color * 0.35f, 0.7f, 0.1f);
            m.SetColor("_EmissionColor", color * intensity);
            return m;
        }

        // ---------------------------------------------------------------- 绳索

        private Vector3 RopeAnchor => new Vector3(-2.55f, 2.8f, 0f);

        private void BuildRope()
        {
            var sim = new RopeSim
            {
                GroundY = 0f,
                Gravity = new Vector3(0f, -GravityStrength, 0f),
                AirDrag = AirDrag,
                SelfCollision = SelfCollision,
                AnchorPos = RopeAnchor
            };
            sim.Build(NodeCount, 0.05f, RopeAnchor);
            sim.SetSpringParams(Stiffness, SpringDamping);
            sim.AnchorPos = RopeAnchor;
            sim.Obstacles = new[]
            {
                new Obstacle(new Vector3(0.55f, 0.5f, 0.3f), 0.5f),
                new Obstacle(new Vector3(-0.65f, 0.32f, -0.6f), 0.32f)
            };

            if (RopeVisual != null) Destroy(RopeVisual.gameObject);
            Rope = sim;
            RopeVisual = RopeRenderer.Create(transform, sim, _ropeMat, _shadowMat);

            if (Interaction == null) Interaction = gameObject.AddComponent<RopeInteraction>();
            Interaction.Sim = sim;
            Interaction.Cam = Cam;
            Interaction.AnchorHandle = _anchorHandle;

            RebuildObstacleViews();
            UpdateAnchorVisual();
        }

        private void RebuildObstacleViews()
        {
            for (int i = 0; i < _obstacleViews.Count; i++)
                if (_obstacleViews[i] != null) Destroy(_obstacleViews[i]);
            _obstacleViews.Clear();
            if (Rope == null || Rope.Obstacles == null) return;

            for (int i = 0; i < Rope.Obstacles.Length; i++)
            {
                var ob = Rope.Obstacles[i];
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "障碍物";
                go.transform.SetParent(transform, false);
                go.transform.position = ob.center;
                go.transform.localScale = Vector3.one * (ob.radius * 2f);
                go.GetComponent<MeshRenderer>().sharedMaterial = _obstacleMat;
                Destroy(go.GetComponent<Collider>());
                _obstacleViews.Add(go);
            }
        }

        private void UpdateAnchorVisual()
        {
            if (_anchorHandle == null || Rope == null) return;
            _anchorHandle.position = Rope.AnchorPos;
        }

        public void ResetRope()
        {
            if (Rope == null) return;
            Rope.Reset();
            Rope.AnchorPos = RopeAnchor;
            Rope.Obstacles = new[]
            {
                new Obstacle(new Vector3(0.55f, 0.5f, 0.3f), 0.5f),
                new Obstacle(new Vector3(-0.65f, 0.32f, -0.6f), 0.32f)
            };
            UpdateAnchorVisual();
            ClearEnergy();
            RefreshCoupling();
        }

        public void CutRope()
        {
            if (Rope == null) return;
            int mid = Rope.Count / 2;
            Rope.CutSpring(mid - 1);
            Rope.CutSpring(mid);
        }

        public void SetNodeCount(int count)
        {
            count = Mathf.Clamp(count, 30, 160);
            if (count == NodeCount) return;
            NodeCount = count;
            Vector3 anchor = Rope != null ? Rope.AnchorPos : RopeAnchor;
            BuildRope();
            Rope.AnchorPos = anchor;
            UpdateAnchorVisual();
        }

        public void SetStiffness(float value)
        {
            Stiffness = Mathf.Clamp(value, 500f, 20000f);
            if (Rope != null) Rope.SetSpringParams(Stiffness, SpringDamping);
        }

        public void SetSpringDamping(float value)
        {
            SpringDamping = Mathf.Clamp(value, 0.05f, 3f);
            if (Rope != null) Rope.SetSpringParams(Stiffness, SpringDamping);
        }

        public void SetAirDrag(float value)
        {
            AirDrag = Mathf.Clamp(value, 0f, 1f);
            if (Rope != null) Rope.AirDrag = AirDrag;
        }

        public void SetGravity(float value)
        {
            GravityStrength = Mathf.Clamp(value, 0f, 20f);
            if (Rope != null) Rope.Gravity = new Vector3(0f, -GravityStrength, 0f);
        }

        public void SetSelfCollision(bool value)
        {
            SelfCollision = value;
            if (Rope != null) Rope.SelfCollision = value;
        }

        public void ApplyRopePreset(int index)
        {
            RopePresetIndex = Mathf.Clamp(index, 0, 2);
            switch (index)
            {
                case 0: // 课堂经典
                    Stiffness = 6000f; SpringDamping = 0.55f; AirDrag = 0.06f; GravityStrength = 9.81f;
                    NodeCount = 80; SelfCollision = true;
                    break;
                case 1: // 软绳
                    Stiffness = 1800f; SpringDamping = 0.32f; AirDrag = 0.09f; GravityStrength = 9.81f;
                    NodeCount = 80; SelfCollision = true;
                    break;
                case 2: // 钢丝
                    Stiffness = 16000f; SpringDamping = 1.35f; AirDrag = 0.04f; GravityStrength = 9.81f;
                    NodeCount = 96; SelfCollision = true;
                    break;
            }
            BuildRope();
            ClearEnergy();
        }

        // ---------------------------------------------------------------- 粒子

        private void RebuildParticles()
        {
            if (Particles != null)
            {
                Particles.Dispose();
                Particles = null;
            }

            bool gpu = UseGpu && SystemInfo.supportsComputeShaders;
            if (gpu)
            {
                var g = new GPUParticles(ParticleCfg);
                if (g.Ready) Particles = g;
                else g.Dispose();
            }
            if (Particles == null)
            {
                Particles = new CPUParticles(ParticleCfg);
            }
        }

        public void SetBackend(bool gpu)
        {
            if (UseGpu == gpu) return;
            UseGpu = gpu;
            RebuildParticles();
            RefreshCoupling();
            if (UI != null) UI.RebuildContent();
        }

        public void SetParticlePreset(ParticlePreset preset)
        {
            CurrentPreset = preset;
            ParticlePresets.Apply(ParticleCfg, preset);
            ApplyParticleScales();
            if (Particles != null) Particles.Reset();
            if (UI != null) UI.RebuildContent();
        }

        private void ApplyParticleScales()
        {
            ParticleCfg.SizeMin *= ParticleSizeScale;
            ParticleCfg.SizeMax *= ParticleSizeScale;
            ParticleCfg.LifeMin *= ParticleLifeScale;
            ParticleCfg.LifeMax *= ParticleLifeScale;
        }

        public void SetParticleSizeScale(float scale)
        {
            ParticleSizeScale = Mathf.Clamp(scale, 0.4f, 2.4f);
            ParticlePresets.Apply(ParticleCfg, CurrentPreset);
            ApplyParticleScales();
            if (Particles != null) Particles.Reset();
        }

        public void SetParticleLifeScale(float scale)
        {
            ParticleLifeScale = Mathf.Clamp(scale, 0.4f, 2.5f);
            ParticlePresets.Apply(ParticleCfg, CurrentPreset);
            ApplyParticleScales();
            if (Particles != null) Particles.Reset();
        }

        public void SetEmissionRate(float rate)
        {
            ParticleCfg.EmissionRate = Mathf.Clamp(rate, 500f, 30000f);
        }

        public void SetTurbulence(float value)
        {
            ParticleCfg.Turbulence = Mathf.Clamp(value, 0f, 3f);
        }

        public void SetAttractMode(int mode)
        {
            AttractMode = Mathf.Clamp(mode, 0, 2);
        }

        public void SetVortex(bool on)
        {
            Vortex = on;
            ParticleCfg.VortexStrength = on ? 2.2f : 0f;
        }

        public void ResetParticles()
        {
            if (Particles != null) Particles.Reset();
        }

        public void SetCouplingStrength(float value)
        {
            ParticleCfg.RopeFlowStrength = Mathf.Clamp(value, 0f, 3f);
            ParticleCfg.RopePush = 1.2f + ParticleCfg.RopeFlowStrength * 1.6f;
        }

        public void SetCoupledJet(float rate)
        {
            ParticleCfg.EmissionRate = Mathf.Clamp(rate, 5000f, 30000f);
        }

        private void RefreshCoupling()
        {
            if (Rope == null) return;
            bool coupling = Mode == PlaygroundMode.Coupled && Particles != null;
            Rope.FlowSampler = coupling
                ? new Func<Vector3, Vector3>(p => Particles.SampleFlow(p, Rope) * ParticleCfg.RopeFlowStrength)
                : null;
        }

        // ---------------------------------------------------------------- 模式与循环

        public void SetMode(PlaygroundMode mode, bool immediate = false)
        {
            Mode = mode;
            if (RopeVisual != null) RopeVisual.SetVisible(mode != PlaygroundMode.Particles);
            bool coupling = mode == PlaygroundMode.Coupled;
            ParticleCfg.RopeCoupling = coupling;

            if (mode == PlaygroundMode.Rope)
            {
                ParticleCfg.VortexStrength = Vortex ? 2.2f : 0f;
            }
            else if (mode == PlaygroundMode.Particles)
            {
                ParticlePresets.Apply(ParticleCfg, CurrentPreset);
                ApplyParticleScales();
                ParticleCfg.VortexStrength = Vortex ? 2.2f : 0f;
            }
            else
            {
                ParticlePresets.Apply(ParticleCfg, ParticlePreset.Fountain);
                ParticleCfg.EmitterPos = new Vector3(-1.25f, 0.12f, 0f);
                ParticleCfg.EmitterDir = new Vector3(0.45f, 1f, 0f);
                ParticleCfg.Cone = 15f;
                ParticleCfg.SpeedMin = 6.0f;
                ParticleCfg.SpeedMax = 8.5f;
                ParticleCfg.LifeMin = 2.0f;
                ParticleCfg.LifeMax = 2.9f;
                ParticleCfg.EmissionRate = 12000f;
                ParticleCfg.Turbulence = 0.35f;
                ParticleCfg.ColorA = new Color(0.30f, 0.90f, 1f);
                ParticleCfg.ColorB = new Color(0.65f, 0.40f, 1f);
                ParticleCfg.VortexStrength = 0f;
                ParticleCfg.VortexCenter = new Vector3(-1.0f, 1.6f, 0f);
                ParticleCfg.RopeFlowStrength = 2.2f;
                ParticleCfg.RopePush = 4.2f;
                ApplyParticleScales();
            }

            if (Particles != null) Particles.Reset();

            RefreshCoupling();

            if (Interaction != null) Interaction.enabled = mode != PlaygroundMode.Coupled;

            if (Rig != null)
            {
                if (mode == PlaygroundMode.Rope) Rig.Focus(new Vector3(-0.45f, 1.45f, 0f), 8.8f);
                else if (mode == PlaygroundMode.Particles) Rig.Focus(new Vector3(0f, 1.5f, 0f), 7.8f);
                else Rig.Focus(new Vector3(-0.8f, 1.4f, 0f), 9.0f);
            }

            ClearEnergy();
            if (UI != null) UI.OnModeChanged(mode);
        }

        public void TogglePause()
        {
            Paused = !Paused;
            if (UI != null) UI.RefreshImmediate();
        }

        public void StepOnce()
        {
            Paused = true;
            _stepOnce = true;
            if (UI != null) UI.RefreshImmediate();
        }

        public void SetTimeScale(float scale)
        {
            TimeScale = Mathf.Clamp(scale, 0.05f, 1.5f);
        }

        public void ResetAll()
        {
            ResetRope();
            ResetParticles();
            _accum = 0f;
        }

        private void ClearEnergy()
        {
            EnergyCount = 0;
            EnergyHead = 0;
        }

        private void Update()
        {
            if (!_ready) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _fpsSmooth = Mathf.Lerp(_fpsSmooth <= 0f ? 1f / Mathf.Max(dt, 1e-4f) : _fpsSmooth, 1f / Mathf.Max(dt, 1e-4f), 0.08f);
            Fps = _fpsSmooth;

            HandleShortcuts();
            UpdateParticleMouse();

            bool simulate = !Paused || _stepOnce;
            float scaled = Paused ? FixedStep : dt * TimeScale;

            if (simulate)
            {
                if (Paused && _stepOnce)
                {
                    Rope.Step(FixedStep);
                    if (Mode != PlaygroundMode.Rope && Particles != null) Particles.Step(FixedStep, Mode == PlaygroundMode.Coupled ? Rope : null);
                    _stepOnce = false;
                }
                else
                {
                    _accum += scaled;
                    int guard = 0;
                    while (_accum >= FixedStep && guard < 90)
                    {
                        Rope.Step(FixedStep);
                        _accum -= FixedStep;
                        guard++;
                    }
                    if (Mode != PlaygroundMode.Rope && Particles != null)
                    {
                        Particles.Step(scaled, Mode == PlaygroundMode.Coupled ? Rope : null);
                    }
                }

                RecordEnergy();
            }

            if (RopeVisual != null && Mode != PlaygroundMode.Particles) RopeVisual.Rebuild();
            if (Mode != PlaygroundMode.Rope && Particles != null) Particles.Render(Cam);
            UpdateAnchorVisual();

            if (UI != null) UI.Tick(dt);
        }

        private void HandleShortcuts()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                SetMode((PlaygroundMode)(((int)Mode + 1) % 3));
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetMode(PlaygroundMode.Rope);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetMode(PlaygroundMode.Particles);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetMode(PlaygroundMode.Coupled);
            if (Input.GetKeyDown(KeyCode.Space)) TogglePause();
            if (Input.GetKeyDown(KeyCode.R)) ResetAll();
            if (Input.GetKeyDown(KeyCode.C) && Mode == PlaygroundMode.Rope) CutRope();
            if (Input.GetKeyDown(KeyCode.Period)) StepOnce();
        }

        private void UpdateParticleMouse()
        {
            if (Mode == PlaygroundMode.Rope || Particles == null) return;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Plane plane = new Plane(-Cam.transform.forward, new Vector3(0f, _mouseWorldY, 0f));
            Ray ray = Cam.ScreenPointToRay(Input.mousePosition);
            float enter;
            if (plane.Raycast(ray, out enter))
            {
                ParticleCfg.MousePos = ray.GetPoint(enter);
            }

            bool hold = Input.GetMouseButton(0) && !overUI;
            float strength = 0f;
            if (hold && AttractMode == 1) strength = 7.5f;
            else if (hold && AttractMode == 2) strength = -7.5f;
            ParticleCfg.AttractStrength = strength;
        }

        private void RecordEnergy()
        {
            EnergyK[EnergyHead] = Rope.EnergyKinetic;
            EnergyS[EnergyHead] = Rope.EnergySpring;
            EnergyG[EnergyHead] = Rope.EnergyGravity;
            EnergyHead = (EnergyHead + 1) % EnergyCapacity;
            EnergyCount = Mathf.Min(EnergyCount + 1, EnergyCapacity);
        }

        public string ModeName
        {
            get
            {
                switch (Mode)
                {
                    case PlaygroundMode.Rope: return "绳索实验室";
                    case PlaygroundMode.Particles: return "粒子实验室";
                    default: return "耦合剧场";
                }
            }
        }
    }
}

