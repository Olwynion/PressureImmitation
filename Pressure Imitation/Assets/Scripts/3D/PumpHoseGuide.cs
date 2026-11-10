using UnityEngine;

namespace ThreeD
{
    [ExecuteAlways, DefaultExecutionOrder(50)]
    public class PumpHoseGuide : MonoBehaviour
    {
        [SerializeField] private Transform _outlet;
        [SerializeField] private Transform _straightExit;
        [SerializeField] private Transform _bend;
        [SerializeField] private Transform _bypass;
        private Renderer[] _pumpRenderers;

        [SerializeField] private float _minimumGuideHeight = 2.8f;

        private void LateUpdate()
        {
            if (_outlet == null || _straightExit == null || _bend == null) return;
            var direction = (_straightExit.position - _outlet.position).normalized;
            // Плавный свободный участок снаружи корпуса, провисающий вниз.
            var position = _outlet.position + direction * 1.15f + Vector3.down * 0.55f;
            position.y = Mathf.Max(position.y, _minimumGuideHeight);
            _bend.position = position;
            if (_bypass == null) return;
            if (_pumpRenderers == null)
            {
                var pump = _outlet.GetComponentInParent<PumpController>();
                if (pump == null) return;
                _pumpRenderers = pump.GetComponentsInChildren<MeshRenderer>();
            }
            float bottom = _outlet.position.y;
            float clearance = 1.2f;
            foreach (var renderer in _pumpRenderers)
            {
                if (renderer == null || !renderer.enabled) continue;
                var bounds = renderer.bounds;
                bottom = Mathf.Min(bottom, bounds.min.y);
                var extent = bounds.extents;
                float projected = Vector3.Dot(bounds.center - _outlet.position, direction)
                    + Mathf.Abs(direction.x) * extent.x + Mathf.Abs(direction.y) * extent.y + Mathf.Abs(direction.z) * extent.z;
                clearance = Mathf.Max(clearance, projected + 0.3f);
            }
            position = _outlet.position + direction * clearance;
            position.y = Mathf.Max(bottom - 0.35f, _minimumGuideHeight);
            _bypass.position = position;
        }
    }
}


