using UnityEngine;

namespace ThreeD
{
    public class AnalogGaugeVisual : MonoBehaviour
    {
        [SerializeField] private PressureController _pressure;
        [SerializeField] private LineRenderer _needle;
        [SerializeField] private float _upperLimit = 6f;
        private float _displayed, _velocity;
        public float DisplayedPressure => _displayed;

        private void Update()
        {
            if (_pressure == null || _needle == null) return;
            float target = Mathf.Clamp(_pressure.GetPressureInKgfPerCm2(), 0f, _upperLimit);
            _displayed = Mathf.SmoothDamp(_displayed, target, ref _velocity, 0.16f);
            float angle = (225f - 270f * _displayed / _upperLimit) * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            _needle.SetPosition(0, -direction * 0.06f);
            _needle.SetPosition(1, direction * 0.34f);
        }
    }
}
