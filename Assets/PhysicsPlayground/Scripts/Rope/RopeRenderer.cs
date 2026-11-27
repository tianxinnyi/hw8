using System.Collections.Generic;
using UnityEngine;

namespace PhysicsPlayground
{
    /// <summary>
    /// 把质点链渲染成有厚度的管状网格，并按应变做“张力热力图”着色。
    /// 同时生成一张贴地的柔和阴影网格。
    /// </summary>
    public class RopeRenderer : MonoBehaviour
    {
        public RopeSim Sim;
        public float TubeRadius = 0.030f;
        public int Sides = 10;
        public float ShadowAlpha = 0.22f;

        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MeshFilter _shadowFilter;
        private MeshRenderer _shadowRenderer;
        private Mesh _mesh;
        private Mesh _shadowMesh;

        private readonly List<Vector3> _verts = new List<Vector3>(4096);
        private readonly List<Vector3> _normals = new List<Vector3>(4096);
        private readonly List<Color> _colors = new List<Color>(4096);
        private readonly List<Vector2> _uvs = new List<Vector2>(4096);
        private readonly List<int> _tris = new List<int>(8192);

        private readonly List<Vector3> _sv = new List<Vector3>(2048);
        private readonly List<Color> _sc = new List<Color>(2048);
        private readonly List<int> _st = new List<int>(2048);

        private static readonly Color StrainLow = new Color(0.20f, 0.86f, 0.84f);
        private static readonly Color StrainMid = new Color(1.00f, 0.80f, 0.28f);
        private static readonly Color StrainHigh = new Color(1.00f, 0.24f, 0.38f);

        public static RopeRenderer Create(Transform parent, RopeSim sim, Material ropeMat, Material shadowMat)
        {
            var go = new GameObject("绳索");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<RopeRenderer>();
            r.Sim = sim;
            r._mesh = new Mesh { name = "RopeTube" };
            r._mesh.MarkDynamic();
            r._filter = go.AddComponent<MeshFilter>();
            r._renderer = go.AddComponent<MeshRenderer>();
            r._filter.sharedMesh = r._mesh;
            r._renderer.sharedMaterial = ropeMat;
            r._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r._renderer.receiveShadows = false;

            var sgo = new GameObject("绳索阴影");
            sgo.transform.SetParent(parent, false);
            r._shadowMesh = new Mesh { name = "RopeShadow" };
            r._shadowMesh.MarkDynamic();
            r._shadowFilter = sgo.AddComponent<MeshFilter>();
            r._shadowRenderer = sgo.AddComponent<MeshRenderer>();
            r._shadowFilter.sharedMesh = r._shadowMesh;
            r._shadowRenderer.sharedMaterial = shadowMat;
            r._shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r._shadowRenderer.receiveShadows = false;
            return r;
        }

        public void SetVisible(bool visible)
        {
            if (_renderer != null) _renderer.enabled = visible;
            if (_shadowRenderer != null) _shadowRenderer.enabled = visible;
        }

        public void Rebuild()
        {
            if (Sim == null) return;
            _verts.Clear(); _normals.Clear(); _colors.Clear(); _uvs.Clear(); _tris.Clear();
            _sv.Clear(); _sc.Clear(); _st.Clear();

            List<List<int>> chains = Sim.BuildChains();
            for (int c = 0; c < chains.Count; c++)
            {
                List<int> chain = chains[c];
                if (chain.Count < 2) continue;
                BuildTube(chain);
                BuildShadow(chain);
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetNormals(_normals);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();

            _shadowMesh.Clear();
            _shadowMesh.SetVertices(_sv);
            _shadowMesh.SetColors(_sc);
            _shadowMesh.SetTriangles(_st, 0);
            _shadowMesh.RecalculateBounds();
        }

        private void BuildTube(List<int> chain)
        {
            int n = chain.Count;
            int sides = Mathf.Max(4, Sides);
            int baseIndex = _verts.Count;
            Vector3 prevNormal = Vector3.zero;

            // 预计算每节切线与半径
            var tangents = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = Sim.Pos[chain[Mathf.Max(0, i - 1)]];
                Vector3 b = Sim.Pos[chain[Mathf.Min(n - 1, i + 1)]];
                Vector3 t = b - a;
                tangents[i] = t.sqrMagnitude > 1e-12f ? t.normalized : Vector3.right;
            }

            for (int i = 0; i < n; i++)
            {
                Vector3 pos = Sim.Pos[chain[i]];
                Vector3 tangent = tangents[i];
                Vector3 normal;
                if (i == 0)
                {
                    normal = Vector3.Cross(tangent, Vector3.up);
                    if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(tangent, Vector3.forward);
                    normal.Normalize();
                }
                else
                {
                    normal = prevNormal - tangent * Vector3.Dot(prevNormal, tangent);
                    if (normal.sqrMagnitude < 1e-6f)
                    {
                        normal = Vector3.Cross(tangent, Vector3.up);
                        if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(tangent, Vector3.forward);
                    }
                    normal.Normalize();
                }
                prevNormal = normal;

                Vector3 binormal = Vector3.Cross(tangent, normal).normalized;
                float strain = Sim.NodeStrain(chain[i]);
                Color col = TensionColor(strain);
                float radius = TubeRadius * (1f - Mathf.Clamp01(strain) * 0.35f);

                for (int s = 0; s < sides; s++)
                {
                    float ang = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 dir = normal * Mathf.Cos(ang) + binormal * Mathf.Sin(ang);
                    _verts.Add(pos + dir * radius);
                    _normals.Add(dir);
                    _colors.Add(col);
                    _uvs.Add(new Vector2(i / (float)(n - 1), s / (float)sides));
                }
            }

            for (int i = 0; i < n - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    int a = baseIndex + i * sides + s;
                    int b = baseIndex + i * sides + s2;
                    int c = baseIndex + (i + 1) * sides + s;
                    int d = baseIndex + (i + 1) * sides + s2;
                    _tris.Add(a); _tris.Add(b); _tris.Add(c);
                    _tris.Add(b); _tris.Add(d); _tris.Add(c);
                }
            }
        }

        private void BuildShadow(List<int> chain)
        {
            int n = chain.Count;
            float y = Sim.GroundY + 0.006f;
            int baseIndex = _sv.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Sim.Pos[chain[i]];
                Vector3 a = Sim.Pos[chain[Mathf.Max(0, i - 1)]];
                Vector3 b = Sim.Pos[chain[Mathf.Min(n - 1, i + 1)]];
                Vector3 dir = b - a;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-8f) dir = Vector3.right;
                dir.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, dir) * (TubeRadius * 1.9f);
                float height = Mathf.Max(0f, p.y - Sim.GroundY);
                float fade = Mathf.Clamp01(1f - height / 4.2f);
                float alpha = ShadowAlpha * fade * fade;
                _sv.Add(new Vector3(p.x - side.x, y, p.z - side.z));
                _sv.Add(new Vector3(p.x + side.x, y, p.z + side.z));
                _sc.Add(new Color(0f, 0f, 0f, alpha));
                _sc.Add(new Color(0f, 0f, 0f, alpha));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = baseIndex + i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                _st.Add(a); _st.Add(c); _st.Add(b);
                _st.Add(b); _st.Add(c); _st.Add(d);
            }
        }

        private static Color TensionColor(float strain)
        {
            float t = Mathf.Clamp01(strain / 0.32f);
            Color col;
            if (t < 0.5f) col = Color.Lerp(StrainLow, StrainMid, t * 2f);
            else col = Color.Lerp(StrainMid, StrainHigh, (t - 0.5f) * 2f);
            // alpha 存发光强度，供着色器做张力辉光
            float glow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.30f, strain));
            col.a = glow * 0.9f;
            return col;
        }
    }
}
