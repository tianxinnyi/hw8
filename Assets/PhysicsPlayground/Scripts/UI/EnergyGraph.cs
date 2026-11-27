using UnityEngine;
using UnityEngine.UI;

namespace PhysicsPlayground.UI
{
    /// <summary>能量曲线：动能 / 弹性势能 / 重力势能三条折线。</summary>
    public class EnergyGraph : MaskableGraphic
    {
        public PlaygroundApp App;
        public Color KineticColor = new Color(0.25f, 0.88f, 0.82f, 1f);
        public Color SpringColor = new Color(1f, 0.72f, 0.3f, 1f);
        public Color GravityColor = new Color(1f, 0.36f, 0.58f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();

            // 网格
            for (int i = 0; i <= 3; i++)
            {
                float y = r.y + r.height * i / 3f;
                AddLine(vh, new Vector2(r.x, y), new Vector2(r.x + r.width, y),
                    new Color(1f, 1f, 1f, 0.06f), 1f);
            }
            for (int i = 0; i <= 4; i++)
            {
                float x = r.x + r.width * i / 4f;
                AddLine(vh, new Vector2(x, r.y), new Vector2(x, r.y + r.height),
                    new Color(1f, 1f, 1f, 0.035f), 1f);
            }

            if (App == null || App.EnergyCount < 2) return;

            int n = App.EnergyCount;
            int cap = PlaygroundApp.EnergyCapacity;
            int start = (App.EnergyHead - n + cap * 2) % cap;

            float maxK = 0.0001f, maxS = 0.0001f, maxG = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                int idx = (start + i) % cap;
                maxK = Mathf.Max(maxK, App.EnergyK[idx]);
                maxS = Mathf.Max(maxS, App.EnergyS[idx]);
                maxG = Mathf.Max(maxG, App.EnergyG[idx]);
            }

            // 三条曲线各自按自身峰值归一，否则重力势能的绝对值会压扁另外两条
            AddSeries(vh, r, App.EnergyK, start, n, maxK, KineticColor);
            AddSeries(vh, r, App.EnergyS, start, n, maxS, SpringColor);
            AddSeries(vh, r, App.EnergyG, start, n, maxG, GravityColor);
        }

        private static void AddSeries(VertexHelper vh, Rect r, float[] data, int start, int n, float max, Color color)
        {
            int cap = PlaygroundApp.EnergyCapacity;
            Vector2 prev = Vector2.zero;
            bool hasPrev = false;
            for (int i = 0; i < n; i++)
            {
                int idx = (start + i) % cap;
                float t = i / (float)(n - 1);
                float x = r.x + r.width * t;
                float y = r.y + 3f + (r.height - 6f) * Mathf.Clamp01(data[idx] / max);
                Vector2 p = new Vector2(x, y);
                if (hasPrev) AddLine(vh, prev, p, color, 2f);
                prev = p;
                hasPrev = true;
            }
        }

        private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, Color color, float width)
        {
            Vector2 dir = b - a;
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x) * (width * 0.5f);

            var quad = new UIVertex[4];
            for (int i = 0; i < 4; i++)
            {
                quad[i].color = color;
                quad[i].uv0 = Vector2.zero;
            }
            quad[0].position = a - n;
            quad[1].position = a + n;
            quad[2].position = b + n;
            quad[3].position = b - n;
            vh.AddUIVertexQuad(quad);
        }
    }
}