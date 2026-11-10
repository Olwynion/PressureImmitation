using UnityEngine;

namespace ThreeD
{
    public class InstrumentInspection : MonoBehaviour
    {
        [System.Serializable]
        public class Target
        {
            public Transform Root;
            public Vector3 LocalCenter;
            public Vector3 LocalNormal = Vector3.left;
            public Vector3 LocalUp = Vector3.up;
            public float Distance = 4f;
            public float HitRadius = 1.5f;
        }

        [SerializeField] private Camera _camera;
        [SerializeField] private PlayerController _player;
        [SerializeField] private InteractionSystem _interaction;
        [SerializeField] private Target[] _targets;
        [SerializeField] private TMPro.TextMeshProUGUI _hint;
        private Vector3 _savedPosition;
        private Quaternion _savedRotation;
        private float _savedFov, _savedNear;
        private bool _savedPlayer, _savedInteraction, _savedCursor;
        private Target _current;
        public bool IsInspecting => _current != null;

        private void Update()
        {
            if (Time.timeScale == 0f) { SetHint(""); return; }
            if (IsInspecting)
            {
                SetHint("[F] Вернуться  ·  [Esc] Закрыть осмотр");
                if (Input.GetKeyDown(KeyCode.F)) EndInspection();
                return;
            }
            if (_camera == null || _interaction == null || _interaction.IsActionActive()) { SetHint(""); return; }
            Target target = null;
            if (Physics.Raycast(_camera.ViewportPointToRay(new Vector3(0.5f, 0.5f)), out var hit, 25f))
                foreach (var candidate in _targets)
                    if (candidate.Root != null && Vector3.Distance(hit.point, candidate.Root.TransformPoint(candidate.LocalCenter)) <= candidate.HitRadius)
                    { target = candidate; break; }
            SetHint(target == null ? "" : "[F] Осмотреть прибор");
            if (target != null && Input.GetKeyDown(KeyCode.F)) BeginInspection(target);
        }

        public void BeginInspection(Target target)
        {
            if (IsInspecting || target == null || target.Root == null || _camera == null || Time.timeScale == 0f) return;
            _savedPosition = _camera.transform.localPosition;
            _savedRotation = _camera.transform.localRotation;
            _savedFov = _camera.fieldOfView;
            _savedNear = _camera.nearClipPlane;
            _savedPlayer = _player.enabled;
            _savedInteraction = _interaction.enabled;
            _savedCursor = _player.IsCursorLocked();
            _player.enabled = false;
            _interaction.enabled = false;
            _player.ForceCursorLock(false);
            _current = target;
            SetHint("[F] Вернуться  ·  [Esc] Закрыть осмотр");
        }

        private void LateUpdate()
        {
            if (!IsInspecting || _current.Root == null) return;
            var center = _current.Root.TransformPoint(_current.LocalCenter);
            var normal = _current.Root.TransformDirection(_current.LocalNormal).normalized;
            var up = _current.Root.TransformDirection(_current.LocalUp).normalized;
            float t = 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, center + normal * _current.Distance, t);
            _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, Quaternion.LookRotation(-normal, up), t);
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, 38f, t);
            _camera.nearClipPlane = 0.02f;
        }

        public void EndInspection()
        {
            if (!IsInspecting) return;
            _current = null;
            _camera.transform.localPosition = _savedPosition;
            _camera.transform.localRotation = _savedRotation;
            _camera.fieldOfView = _savedFov;
            _camera.nearClipPlane = _savedNear;
            _player.enabled = _savedPlayer;
            _interaction.enabled = _savedInteraction;
            _player.ForceCursorLock(_savedCursor);
            SetHint("");
        }

        private void SetHint(string text)
        {
            if (_interaction != null && _interaction.SetInspectionHint(text, IsInspecting))
            {
                if (_hint != null) _hint.text = "";
                return;
            }
            if (_hint != null && _hint.text != text) _hint.text = text;
        }

        private void OnDisable() { EndInspection(); SetHint(""); }
    }
}


