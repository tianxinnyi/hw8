using UnityEngine;
using UnityEngine.EventSystems;

namespace PhysicsPlayground
{
    /// <summary>
    /// 绳索交互：左键抓取任意质点甩动、Shift + 左键划动剪断、左键拖动固定端锚点。
    /// 右键/中键留给相机轨道。
    /// </summary>
    public class RopeInteraction : MonoBehaviour
    {
        public RopeSim Sim;
        public Camera Cam;
        public Transform AnchorHandle;
        public float GrabRadius = 0.24f;
        public float CutRadius = 0.16f;

        public bool IsGrabbing => _grabNode >= 0 || _draggingAnchor;
        public bool IsCutting { get; private set; }
        public int LastCutFrame { get; private set; }

        private int _grabNode = -1;
        private bool _draggingAnchor;
        private Vector3 _grabOffset;
        private Plane _dragPlane;
        private Vector3 _lastAnchorPos;

        private static bool PointerOverUI =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private void Update()
        {
            if (Sim == null || Cam == null) return;

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            IsCutting = shift;

            if (Input.GetMouseButtonDown(0) && !PointerOverUI)
            {
                if (shift) TryCut();
                else BeginDrag();
            }

            if (Input.GetMouseButton(0))
            {
                if (shift) TryCut();
                else Drag();
            }

            if (Input.GetMouseButtonUp(0))
            {
                EndDrag();
            }
        }

        private Ray MouseRay()
        {
            return Cam.ScreenPointToRay(Input.mousePosition);
        }

        private void BeginDrag()
        {
            Ray ray = MouseRay();

            if (AnchorHandle != null && DistanceRayPoint(ray, AnchorHandle.position) < GrabRadius * 1.4f)
            {
                _draggingAnchor = true;
                _lastAnchorPos = Sim.AnchorPos;
                StartPlane(Sim.AnchorPos, ray);
                return;
            }

            int best = -1;
            float bestDist = GrabRadius;
            for (int i = 0; i < Sim.Count; i++)
            {
                float d = DistanceRayPoint(ray, Sim.Pos[i]);
                if (d < bestDist) { bestDist = d; best = i; }
            }

            if (best >= 0)
            {
                _grabNode = best;
                Sim.GrabbedNode = best;
                StartPlane(Sim.Pos[best], ray);
                _grabOffset = Sim.Pos[best] - ProjectOnPlane(ray);
            }
        }

        private void StartPlane(Vector3 point, Ray ray)
        {
            _dragPlane = new Plane(-Cam.transform.forward, point);
            _grabOffset = Vector3.zero;
        }

        private Vector3 ProjectOnPlane(Ray ray)
        {
            float enter;
            if (_dragPlane.Raycast(ray, out enter)) return ray.GetPoint(enter);
            return ray.origin + ray.direction * 8f;
        }

        private void Drag()
        {
            if (_grabNode < 0 && !_draggingAnchor) return;
            Vector3 hit = ProjectOnPlane(MouseRay());

            if (_draggingAnchor)
            {
                Vector3 delta = hit + _grabOffset - _lastAnchorPos;
                Vector3 target = _lastAnchorPos + delta;
                target.y = Mathf.Max(Sim.GroundY + 0.4f, target.y);
                Sim.AnchorPos = target;
                Sim.AnchorVel = Vector3.zero;
                _lastAnchorPos = target;
                if (AnchorHandle != null) AnchorHandle.position = target;
            }
            else
            {
                Sim.GrabTarget = hit + _grabOffset;
            }
        }

        private void EndDrag()
        {
            _grabNode = -1;
            _draggingAnchor = false;
            if (Sim != null) Sim.GrabbedNode = -1;
        }

        private void TryCut()
        {
            Ray ray = MouseRay();
            for (int s = 0; s < Sim.Springs.Length; s++)
            {
                if (Sim.Springs[s].broken) continue;
                int a = Sim.Springs[s].a;
                int b = Sim.Springs[s].b;
                Vector3 pa = Sim.Pos[a];
                Vector3 pb = Sim.Pos[b];
                float best = float.MaxValue;
                for (int k = 0; k <= 4; k++)
                {
                    Vector3 p = Vector3.Lerp(pa, pb, k / 4f);
                    float d = DistanceRayPoint(ray, p);
                    if (d < best) best = d;
                }
                if (best < CutRadius)
                {
                    Sim.CutSpring(s);
                    LastCutFrame = Time.frameCount;
                    break;
                }
            }
        }

        private static float DistanceRayPoint(Ray ray, Vector3 point)
        {
            Vector3 toPoint = point - ray.origin;
            float t = Mathf.Max(0f, Vector3.Dot(toPoint, ray.direction));
            return (point - (ray.origin + ray.direction * t)).magnitude;
        }
    }
}