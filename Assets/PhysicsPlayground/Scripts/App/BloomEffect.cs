using UnityEngine;

namespace PhysicsPlayground
{
    /// <summary>轻量自写 Bloom：阈值提取 -> 半分辨率高斯模糊 -> 叠加。无需额外后处理包。</summary>
    [RequireComponent(typeof(Camera))]
    public class BloomEffect : MonoBehaviour
    {
        public float Threshold = 0.85f;
        public float Intensity = 1.05f;
        public float Blur = 2.2f;
        public int Iterations = 2;

        private Material _material;

        private void OnEnable()
        {
            Shader shader = Resources.Load<Shader>("Shaders/Bloom");
            if (shader != null)
            {
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
        }

        private void OnDisable()
        {
            if (_material != null)
            {
                Destroy(_material);
                _material = null;
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (_material == null)
            {
                Graphics.Blit(src, dst);
                return;
            }

            int w = Mathf.Max(2, src.width / 4);
            int h = Mathf.Max(2, src.height / 4);
            RenderTexture bright = RenderTexture.GetTemporary(w, h, 0, src.format);
            RenderTexture tmp = RenderTexture.GetTemporary(w, h, 0, src.format);

            _material.SetFloat("_Threshold", Threshold);
            Graphics.Blit(src, bright, _material, 0);

            for (int i = 0; i < Iterations; i++)
            {
                _material.SetFloat("_Blur", Blur * (1f + i * 1.6f));
                Graphics.Blit(bright, tmp, _material, 1);
                Graphics.Blit(tmp, bright, _material, 2);
            }

            _material.SetTexture("_BloomTex", bright);
            _material.SetFloat("_Intensity", Intensity);
            Graphics.Blit(src, dst, _material, 3);

            RenderTexture.ReleaseTemporary(bright);
            RenderTexture.ReleaseTemporary(tmp);
        }
    }
}