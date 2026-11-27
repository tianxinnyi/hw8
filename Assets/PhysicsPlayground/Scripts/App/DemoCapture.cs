using System.Collections;
using System.IO;
using UnityEngine;

namespace PhysicsPlayground
{
    /// <summary>
    /// 演示录制：带 -autocapture 参数启动时，自动依次切换三种模式并截图，用于生成 README 配图。
    /// 正常游玩不受影响。
    /// </summary>
    public class DemoCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeCreate()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-autocapture") < 0) return;
            var go = new GameObject("演示录制");
            go.AddComponent<DemoCapture>();
        }

        private IEnumerator Start()
        {
            var app = PlaygroundApp.Instance;
            if (app == null) yield break;

            yield return new WaitForSeconds(3.5f);
            yield return StartCoroutine(Capture("01_rope"));

            app.SetMode(PlaygroundMode.Particles);
            yield return new WaitForSeconds(4.0f);
            Debug.Log("[诊断] " + app.ParticleDiag());
            yield return StartCoroutine(Capture("02_particles"));

            app.SetBackend(false);
            yield return new WaitForSeconds(3.0f);
            yield return StartCoroutine(Capture("03_cpu"));

            app.SetBackend(true);
            app.SetMode(PlaygroundMode.Coupled);
            yield return new WaitForSeconds(4.0f);
            Debug.Log("[诊断] 耦合 " + app.ParticleDiag());
            yield return StartCoroutine(Capture("04_coupled"));

            app.SetTimeScale(0.25f);
            yield return new WaitForSeconds(2.0f);
            yield return StartCoroutine(Capture("05_slowmotion"));

            app.SetTimeScale(1f);
            app.SetMode(PlaygroundMode.Rope);
            app.CutRope();
            yield return new WaitForSeconds(1.0f);
            yield return StartCoroutine(Capture("06_cut"));

            app.SetMode(PlaygroundMode.Particles);
            app.SetParticlePreset(ParticlePreset.Nebula);
            yield return new WaitForSeconds(3.5f);
            yield return StartCoroutine(Capture("07_nebula"));

            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        private static IEnumerator Capture(string name)
        {
            string dir = CaptureDir;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[演示录制] " + path);
            // CaptureScreenshot 在帧末才真正读取后备缓冲，必须等一帧再切换状态
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        private static string CaptureDir
        {
            get
            {
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (args[i] == "-captureDir") return args[i + 1];
                }
                return Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Screenshots");
            }
        }
    }
}


