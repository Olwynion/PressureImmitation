using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IKCSU260.Display
{
    [DefaultExecutionOrder(300)]
    public sealed class IKSULcdPresentation : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private CanvasGroup _ink;
        [SerializeField] private Image _background;
        [SerializeField] private TextMeshProUGUI _primary;
        [SerializeField] private TextMeshProUGUI _header;
        [SerializeField] private TextMeshProUGUI _unit;
        [SerializeField] private TextMeshProUGUI _boot;
        [SerializeField] private TextMeshProUGUI[] _rows;
        [SerializeField] private Image[] _selection;
        [SerializeField] private TextMeshProUGUI[] _statusFields;
        private readonly string[] _lastStatus = new string[4];
        private bool _powered, _backlight = true, _dirty = true;
        private float _power, _bootUntil, _flashUntil;
        private Color _pixel = new Color32(38, 53, 45, 255);
        private Color _paper = new Color32(172, 189, 144, 255);


        public string CalibrationStatus { get; private set; }

        public void Initialize()
        {
            foreach (var field in _statusFields)
            {
                field.fontSize = 48;
                field.fontSizeMax = 48;
                field.fontSizeMin = 28;
                field.enableAutoSizing = true;
                field.margin = Vector4.zero;
            }
            SetPower(false);
        }

        public void SetPower(bool on)
        {
            if (on && !_powered) _bootUntil = Time.unscaledTime + 0.45f;
            _powered = on;
            _dirty = true;
        }

        public void SetBacklight(bool on) { _backlight = on; _dirty = true; }
        public void Flash(float duration) { _flashUntil = Time.unscaledTime + Mathf.Max(0, duration); _dirty = true; }

        public void Present(string text, bool measurement, bool menu, Color ink)
        {

            _dirty = true;
            _unit.text = "";
            CalibrationStatus = null;
            foreach (var row in _rows) row.enabled = false;
            foreach (var selection in _selection) selection.enabled = false;
            _primary.enabled = !menu;
            _primary.margin = new Vector4(12, 4, 12, 4);
            _primary.fontSizeMax = measurement ? 118 : 76;
            _primary.fontSizeMin = 28;
            _primary.enableAutoSizing = true;
            _primary.overflowMode = TextOverflowModes.Masking;
            _header.text = measurement ? "ИЗМЕРЕНИЕ" : text.StartsWith("Поверка ЭПД") ? "ПОВЕРКА" :
                text.Contains("ПРОТОКОЛ") || text.Contains("ХОД]") || text.Contains("[ИТОГ]") ? "ПРОТОКОЛ" : "ИКСУ-260";
            if (menu)
            {
                var lines = DisplayStringUtils.Clean(text).Split('\n');
                int index = 0;
                bool heading = false;
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    if (!heading) { _header.text = line.Trim(); heading = true; continue; }
                    if (index >= _rows.Length) break;
                    bool selected = line.TrimStart().StartsWith(">");
                    int rowCount = Mathf.Min(4, System.Array.FindAll(lines, lineText => !string.IsNullOrWhiteSpace(lineText)).Length - 1);
                    float rowHeight = 0.64f / Mathf.Max(1, rowCount);
                    float top = 0.80f - index * rowHeight;
                    var rowRect = _rows[index].rectTransform;
                    rowRect.anchorMin = new Vector2(0.055f, top - rowHeight + 0.008f);
                    rowRect.anchorMax = new Vector2(0.95f, top);
                    rowRect.offsetMin = rowRect.offsetMax = Vector2.zero;
                    var band = _selection[index].rectTransform;
                    band.anchorMin = new Vector2(0.03f, top - rowHeight + 0.008f);
                    band.anchorMax = new Vector2(0.97f, top);
                    band.offsetMin = band.offsetMax = Vector2.zero;
                    _rows[index].fontSizeMax = rowCount <= 3 ? 86 : 68;
                    _rows[index].fontSizeMin = 36;
                    _rows[index].text = line.Trim().TrimStart('>').TrimStart();
                    _rows[index].enabled = true;
                    _rows[index].color = selected ? new Color(_paper.r, _paper.g, _paper.b, ink.a) : ink;
                    _selection[index].color = ink;
                    _selection[index].enabled = selected;
                    index++;
                }
            }
            else if (measurement && TrySplitMeasurement(text, out var value, out var unit))
            {
                _primary.text = value;
                _unit.text = unit;
            }
            if (!menu && !measurement)
            {
                var lines = DisplayStringUtils.Clean(text).Split('\n');
                string Find(string prefix)
                {
                    foreach (var line in lines) if (line.TrimStart().StartsWith(prefix)) return System.Text.RegularExpressions.Regex.Replace(line.Trim(), @"\s+", " ");
                    return "";
                }
                if (text.StartsWith("УСТАНОВКА ПРЕДЕЛОВ"))
                {
                    _header.text = "ПРЕДЕЛЫ";
                    _primary.text = Find("НПИ:") + "\n" + Find("ВПИ:") + "\n" +
                        (text.Contains("Нижний предел:") ? Find("Нижний предел:").Replace("Нижний предел:", "Ввод НПИ:") : Find("Верхний предел:").Replace("Верхний предел:", "Ввод ВПИ:"));
                }
                else if (text.StartsWith("[ПРЯМОЙ ХОД]") || text.StartsWith("[ОБРАТНЫЙ ХОД]") || text.StartsWith("[ИТОГ]") || text.StartsWith("ПРОТОКОЛ ПОВЕРКИ"))
                {
                    _header.text = lines[0].Trim('[', ']');
                    _primary.text = string.Join("\n", System.Array.FindAll(lines, lineText => !string.IsNullOrWhiteSpace(lineText) && lineText != lines[0] && !lineText.StartsWith("---")));
                }                else if (text.StartsWith("Поверка ЭПД"))
                {
                    _header.text = Find("Точка") + (text.Contains("ОБРАТНЫЙ") ? " ↓" : " ↑");
                    CalibrationStatus = Find("Погр.:").Replace("Погр.:", "Погрешность:");
                    _primary.text = Find("Рэт. зад.:").Replace("Рэт. зад.:", "Зад:") + "\n" +
                        Find("Рэт. факт:").Replace("Рэт. факт:", "Эт:") + "\n" +
                        Find("Pизм:").Replace("Pизм:", "ПД:") + "\n" +
                        Find("Iизм:").Replace("Iизм:", "I:");
                }
            }
            _unit.fontSizeMax = 72;
            _unit.enabled = !string.IsNullOrEmpty(_unit.text);
            var rect = _primary.rectTransform;
            rect.anchorMax = new Vector2(_unit.enabled ? 0.76f : 0.98f, 0.80f);
            _header.color = ink;
            _unit.color = ink;
        }

        public static bool TrySplitMeasurement(string text, out string value, out string unit)
        {
            value = text == null ? "" : text.Trim();
            unit = "";
            int space = value.LastIndexOf(' ');
            if (space <= 0 || value.Contains("\n")) return false;
            var candidate = value.Substring(0, space).Trim();
            if (!double.TryParse(candidate.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out _)) return false;
            unit = value.Substring(space + 1).Trim();
            value = candidate;
            return unit.Length > 0;
        }

        private void LateUpdate()
        {
            float power = Mathf.MoveTowards(_power, _powered ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (!Mathf.Approximately(power, _power)) { _power = power; _dirty = true; }
            bool boot = _powered && Time.unscaledTime < _bootUntil;
            if (_boot.enabled != boot) { _boot.enabled = boot; _dirty = true; }
            float alpha = boot || Time.unscaledTime < _flashUntil ? 0f : _power;
            if (!Mathf.Approximately(_ink.alpha, alpha)) { _ink.alpha = alpha; _dirty = true; }
            _boot.color = new Color(_pixel.r, _pixel.g, _pixel.b, _power);
            _background.color = Color.Lerp(new Color(0.55f, 0.60f, 0.48f), Color.white, _power * (_backlight ? 1f : 0.5f));
            for (int i = 0; i < _statusFields.Length; i++)
            {
                if (_lastStatus[i] == _statusFields[i].text) continue;
                _lastStatus[i] = _statusFields[i].text;
                _dirty = true;
            }
            if (!_dirty || _camera == null) return;
            Canvas.ForceUpdateCanvases();
            _camera.Render();
            _dirty = false;
        }
    }
}




