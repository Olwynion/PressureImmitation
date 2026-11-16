using UnityEngine;

namespace ThreeD
{
    [ExecuteAlways, DefaultExecutionOrder(100), RequireComponent(typeof(LineRenderer))]
    public class FlexibleConnection : MonoBehaviour
    {
        [SerializeField] private Transform[] _anchors;
        [SerializeField, Range(4, 32)] private int _samplesPerSegment = 16;
        [SerializeField] private bool _preserveOutletTangent;
        [SerializeField] private int _freeCurveSegments;
        [SerializeField] private bool _preserveEndpointTangent;
        private LineRenderer _line;
        private Vector3[] _lastAnchors, _points;

        public Transform[] GetAnchors() => _anchors == null ? new Transform[0] : (Transform[])_anchors.Clone();
        public void SetAnchors(Transform[] anchors)
        {
            _anchors = anchors;
            Refresh(true);
        }

        private void OnEnable() { _line = GetComponent<LineRenderer>(); Refresh(true); }
        private void LateUpdate() { Refresh(false); }

        public void Refresh(bool force = false)
        {
            if (_line == null) _line = GetComponent<LineRenderer>();
            if (_anchors == null || _anchors.Length < 2) { _line.positionCount = 0; return; }
            foreach (var anchor in _anchors) if (anchor == null) { _line.positionCount = 0; return; }
            bool changed = force || _lastAnchors == null || _lastAnchors.Length != _anchors.Length;
            if (!changed)
                for (int i = 0; i < _anchors.Length; i++)
                    if ((_anchors[i].position - _lastAnchors[i]).sqrMagnitude > 0.000001f) { changed = true; break; }
            if (!changed) return;
            int samples = Mathf.Clamp(_samplesPerSegment, 4, 32);
            int count = (_anchors.Length - 1) * samples + 1;
            if (_points == null || _points.Length != count) _points = new Vector3[count];
            if (_lastAnchors == null || _lastAnchors.Length != _anchors.Length) _lastAnchors = new Vector3[_anchors.Length];
            for (int i = 0; i < _anchors.Length; i++) _lastAnchors[i] = _anchors[i].position;
            int index = 0;
            for (int segment = 0; segment < _anchors.Length - 1; segment++)
            {
                var a = _lastAnchors[segment]; var b = _lastAnchors[segment + 1];
                var previous = segment == 0 ? a : _lastAnchors[segment - 1];
                var next = segment + 2 < _anchors.Length ? _lastAnchors[segment + 2] : b;
                float reach = Vector3.Distance(a, b) * 0.4f;
                var controlA = a + Vector3.ClampMagnitude((b - previous) * 0.25f, reach);
                var controlB = b - Vector3.ClampMagnitude((next - a) * 0.25f, reach);
                if (segment == 0)
                {
                    controlA = Vector3.Lerp(a, b, 1f / 3f);
                    controlB = Vector3.Lerp(a, b, 2f / 3f);
                }
                else if (segment == 1)
                    controlA = a + Vector3.ClampMagnitude(a - previous, reach);
                // Ограничиваем касательные коридором между креплениями: кабель не уходит за стену на поворотах.
                var minimum = Vector3.Min(a, b) - Vector3.one * 0.03f;
                var maximum = Vector3.Max(a, b) + Vector3.one * 0.03f;
                if (segment >= _freeCurveSegments && (segment != 1 || !_preserveOutletTangent))
                    controlA = new Vector3(Mathf.Clamp(controlA.x, minimum.x, maximum.x), Mathf.Clamp(controlA.y, minimum.y, maximum.y), Mathf.Clamp(controlA.z, minimum.z, maximum.z));
                if (segment >= _freeCurveSegments)
                    controlB = new Vector3(Mathf.Clamp(controlB.x, minimum.x, maximum.x), Mathf.Clamp(controlB.y, minimum.y, maximum.y), Mathf.Clamp(controlB.z, minimum.z, maximum.z));
                if (_preserveEndpointTangent && segment == _anchors.Length - 2)
                {
                    controlA = Vector3.Lerp(a, b, 1f / 3f);
                    controlB = Vector3.Lerp(a, b, 2f / 3f);
                }
                else if (_preserveEndpointTangent && segment == _anchors.Length - 3)
                    controlB = b - (next - b).normalized * Mathf.Min(reach, Vector3.Distance(b, next));
                for (int sample = 0; sample < samples; sample++)
                {
                    float t = sample / (float)samples, u = 1f - t;
                    _points[index++] = u * u * u * a + 3f * u * u * t * controlA + 3f * u * t * t * controlB + t * t * t * b;
                }
            }
            _points[index] = _lastAnchors[_lastAnchors.Length - 1];
            _line.useWorldSpace = true; _line.positionCount = count; _line.SetPositions(_points);
        }
    }
}




