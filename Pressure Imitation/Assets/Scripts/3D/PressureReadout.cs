using System.Globalization;
using TMPro;
using UnityEngine;

namespace ThreeD
{
    public class PressureReadout : MonoBehaviour
    {
        public enum Unit { MPa, KgfPerCm2, KPa }
        [SerializeField] private PressureController _pressure;
        [SerializeField] private TextMeshPro _display;
        [SerializeField] private Unit _unit;
        [SerializeField, Range(0, 4)] private int _precision = 3;
        private float _timer;
        private string _lastText;
        private Laboratory.LabWorkbench _laboratory;
        public void BindLaboratory(Laboratory.LabWorkbench laboratory) { _laboratory = laboratory; RefreshLaboratoryLabels(); }
        public void RefreshLaboratoryLabels()
        {
            if (_laboratory == null || _laboratory.Session == null) return;
            string unit = _laboratory.Session.Definition.Kind == Laboratory.LabKind.Vacuum77 && name == "PD3 Details" ? "кПа" :
                _unit == Unit.MPa ? "МПа" : _unit == Unit.KPa ? "кПа" : "кгс/см²";
            foreach (var label in GetComponentsInChildren<TextMeshPro>(true))
                if (label.name.EndsWith(" unit")) label.text = unit;
        }
        public Transform DisplayTransform => _display == null ? transform : _display.transform;
        private void Start() { _laboratory = FindObjectOfType<Laboratory.LabWorkbench>(); }
        public float Reading
        {
            get
            {
                if (_pressure == null) return 0;
                float mpa = _pressure.GetPressureInMPa();
                if (_laboratory != null && _laboratory.Session != null)
                {
                    // ПД-4 остаётся прибором 7.6 без собственного индикатора.
                    bool active = _laboratory.Session.Definition.Kind == Laboratory.LabKind.Vacuum77 && name == "PD3 Details";
                    if (!active) return 0f;
                    return Laboratory.LabDefinition.Convert(_laboratory.SensorReadingMpa(mpa), "МПа", "кПа");
                }
                return _unit == Unit.MPa ? mpa : _unit == Unit.KPa ? mpa * 1000f : _pressure.GetPressureInKgfPerCm2();
            }
        }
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
