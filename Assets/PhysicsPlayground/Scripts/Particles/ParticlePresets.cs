using UnityEngine;

namespace PhysicsPlayground
{
    public interface IParticleBackend
    {
        ParticleSettings Settings { get; }
        int ActiveCount { get; }
        bool IsGpu { get; }
        void Reset();
        void Step(float dt, RopeSim rope);
        void Render(Camera cam);
        Vector3 SampleFlow(Vector3 p, RopeSim rope);
        void Dispose();
    }

    /// <summary>五套粒子预设，GPU / CPU 共用同一份参数。</summary>
    public static class ParticlePresets
    {
        public static void Apply(ParticleSettings s, ParticlePreset preset)
        {
            s.Preset = preset;
            switch (preset)
            {
                case ParticlePreset.Flame:
                    s.EmitterPos = new Vector3(0f, 0.12f, 0f);
                    s.EmitterDir = new Vector3(0f, 1f, 0f);
                    s.Cone = 16f;
                    s.SpeedMin = 0.5f; s.SpeedMax = 2.0f;
                    s.LifeMin = 0.9f; s.LifeMax = 1.6f;
                    s.SizeMin = 0.05f; s.SizeMax = 0.09f;
                    s.ColorA = new Color(1f, 0.50f, 0.15f);
                    s.ColorB = new Color(1f, 0.14f, 0.05f);
                    s.Gravity = new Vector3(0f, 1.15f, 0f);
                    s.Wind = new Vector3(0f, 0f, 0f);
                    s.Drag = 1.1f;
                    s.Turbulence = 1.0f;
                    s.EmissionRate = 6500f;
                    s.Bounce = 0.1f;
                    break;

                case ParticlePreset.Fountain:
                    s.EmitterPos = new Vector3(0f, 0.12f, 0f);
                    s.EmitterDir = new Vector3(0f, 1f, 0f);
                    s.Cone = 26f;
                    s.SpeedMin = 4.4f; s.SpeedMax = 6.0f;
                    s.LifeMin = 2.6f; s.LifeMax = 3.6f;
                    s.SizeMin = 0.02f; s.SizeMax = 0.045f;
                    s.ColorA = new Color(0.35f, 0.85f, 1f);
                    s.ColorB = new Color(0.55f, 0.45f, 1f);
                    s.Gravity = new Vector3(0f, -9.2f, 0f);
                    s.Wind = new Vector3(0.55f, 0f, 0.15f);
                    s.Drag = 0.06f;
                    s.Turbulence = 0.45f;
                    s.EmissionRate = 6000f;
                    s.Bounce = 0.3f;
                    break;

                case ParticlePreset.Nebula:
                    s.EmitterPos = new Vector3(0f, 1.5f, 0f);
                    s.EmitterDir = new Vector3(0.5f, 0.8f, 0.25f);
                    s.Cone = 82f;
                    s.SpeedMin = 0.12f; s.SpeedMax = 0.85f;
                    s.LifeMin = 2.8f; s.LifeMax = 5.0f;
                    s.SizeMin = 0.03f; s.SizeMax = 0.075f;
                    s.ColorA = new Color(0.55f, 0.35f, 1f);
                    s.ColorB = new Color(0.2f, 0.95f, 0.85f);
                    s.Gravity = new Vector3(0f, 0.02f, 0f);
                    s.Wind = new Vector3(0.08f, 0.04f, 0f);
                    s.Drag = 0.16f;
                    s.Turbulence = 0.85f;
                    s.EmissionRate = 2600f;
                    s.Bounce = 0f;
                    break;

                case ParticlePreset.Fireworks:
                    s.EmitterPos = new Vector3(0f, 0.15f, 0f);
                    s.EmitterDir = new Vector3(0f, 1f, 0f);
                    s.Cone = 52f;
                    s.SpeedMin = 6f; s.SpeedMax = 9.5f;
                    s.LifeMin = 1.4f; s.LifeMax = 2.6f;
                    s.SizeMin = 0.03f; s.SizeMax = 0.07f;
                    s.ColorA = new Color(1f, 0.85f, 0.35f);
                    s.ColorB = new Color(1f, 0.2f, 0.55f);
                    s.Gravity = new Vector3(0f, -6.8f, 0f);
                    s.Wind = new Vector3(0f, 0f, 0f);
                    s.Drag = 0.12f;
                    s.Turbulence = 0.5f;
                    s.EmissionRate = 6500f;
                    s.Bounce = 0.2f;
                    break;

                case ParticlePreset.Waterfall:
                    s.EmitterPos = new Vector3(-1.8f, 3.7f, 0f);
                    s.EmitterDir = new Vector3(0.55f, 0.1f, 0f);
                    s.Cone = 12f;
                    s.SpeedMin = 1.8f; s.SpeedMax = 2.6f;
                    s.LifeMin = 2.2f; s.LifeMax = 3.2f;
                    s.SizeMin = 0.018f; s.SizeMax = 0.04f;
                    s.ColorA = new Color(0.4f, 0.9f, 1f);
                    s.ColorB = new Color(0.2f, 0.5f, 1f);
                    s.Gravity = new Vector3(0f, -6.0f, 0f);
                    s.Wind = new Vector3(0.5f, 0f, 0f);
                    s.Drag = 0.1f;
                    s.Turbulence = 0.6f;
                    s.EmissionRate = 7000f;
                    s.Bounce = 0.35f;
                    break;
            }
        }
    }
}


