using UnityEngine;
using UnityEngine.EventSystems;

namespace PhysicsPlayground
{
    /// <summary>轨道相机：右键旋转、滚轮缩放，带阻尼平滑。</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera Cam;
        public Vector3 Target = new Vector3(0f, 1.35f, 0f);
        public float Distance = 9.2f;
        public float MinDistance = 3.5f;
        public float MaxDistance = 20f;
        public float Yaw = -16f;
        public float Pitch = 14f;
        public float DistanceSmooth = 8f;

        private float _yawTarget;
        private float _pitchTarget;
        private float _distanceTarget;
        private Vector3 _targetSmooth;

        private void Start()
        {
            if (Cam == null) Cam = GetComponent<Camera>();
            _yawTarget = Yaw;
            _pitchTarget = Pitch;
            _distanceTarget = Distance;
            _targetSmooth = Target;
            Apply(1f);
        }

        public void Focus(Vector3 target, float distance)
        {
            Target = target;
            Distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
            _distanceTarget = Distance;
            _targetSmooth = target;
        }

        private void LateUpdate()
        {
            if (Cam == null) return;

            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!overUI && (Input.GetMouseButton(1) || Input.GetMouseButton(2)))
            {
                _yawTarget += Input.GetAxisRaw("Mouse X") * 4.2f;
                _pitchTarget -= Input.GetAxisRaw("Mouse Y") * 3.4f;
                _pitchTarget = Mathf.Clamp(_pitchTarget, 2f, 78f);
            }

            float scroll = Input.mouseScrollDelta.y;
            if (!overUI && Mathf.Abs(scroll) > 0.01f)
            {
                _distanceTarget = Mathf.Clamp(_distanceTarget - scroll * 0.85f, MinDistance, MaxDistance);
            }

            // 键盘微调（便于录屏时稳定构图）
            if (!overUI)
            {
                if (Input.GetKey(KeyCode.Q)) _yawTarget -= 45f * Time.unscaledDeltaTime;
                if (Input.GetKey(KeyCode.E)) _yawTarget += 45f * Time.unscaledDeltaTime;
            }

            Yaw = Mathf.Lerp(Yaw, _yawTarget, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            Pitch = Mathf.Lerp(Pitch, _pitchTarget, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            Distance = Mathf.Lerp(Distance, _distanceTarget, 1f - Mathf.Exp(-DistanceSmooth * Time.unscaledDeltaTime));
            _targetSmooth = Vector3.Lerp(_targetSmooth, Target, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));

            Apply(0f);
        }

        private void Apply(float snap)
        {
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -Distance);
            transform.position = _targetSmooth + offset;
            transform.rotation = Quaternion.LookRotation(_targetSmooth - transform.position, Vector3.up);

            if (Cam != null)
            {
                Cam.fieldOfView = 48f;
            }
        }
    }
}