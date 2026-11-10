using System.Globalization;
using TMPro;
using UnityEngine;

namespace ThreeD
{
    public class PressureReadout : MonoBehaviour
    {
        public enum Unit { MPa, KgfPerCm2 }
        [SerializeField] private PressureController _pressure;
        [SerializeField] private TextMeshPro _display;
        [SerializeField] private Unit _unit;
        [SerializeField, Range(0, 4)] private int _precision = 3;
        private float _timer;
        private string _lastText;
        public float Reading => _pressure == null ? 0f : _unit == Unit.MPa ? _pressure.GetPressureInMPa() : _pressure.GetPressureInKgfPerCm2();
        private void OnEnable() { _timer = 0f; }
        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f || _display == null) return;
            _timer = 0.1f;
            string text = Reading.ToString("F" + _precision, CultureInfo.InvariantCulture);
            if (text != _lastText) { _display.text = text; _lastText = text; }
        }
    }
}
