using TMPro;
using UnityEngine;

namespace ThreeD
{
    [DefaultExecutionOrder(200)]
    public sealed class InteractionHintPanel : MonoBehaviour
    {
        [SerializeField] private RectTransform _panel;
        [SerializeField] private TextMeshProUGUI _text;
        [SerializeField] private CanvasGroup _group;
        private RectTransform _canvas;
        private string _primary = "", _inspection = "", _connection = "";
        private bool _exclusive, _dirty = true;
        private float _width;

        private void Awake()
        {
            _canvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        public void SetPrimary(string text)
        {
            text = text ?? "";
            if (_primary == text) return;
            _primary = text;
            _dirty = true;
        }

        public void SetConnection(string text)
        {
            text = text ?? "";
            if (_connection == text) return;
            _connection = text;
            _dirty = true;
        }

        public void SetInspection(string text, bool exclusive)
        {
            text = text ?? "";
            if (_inspection == text && _exclusive == exclusive) return;
            _inspection = text;
            _exclusive = exclusive;
            _dirty = true;
        }

        private void LateUpdate()
        {
            if (_canvas == null || _panel == null || _text == null || _group == null) return;
            // Правая колонка оставляет нижние клавиши удерживаемого ИКСУ свободными.
            bool portrait = _canvas.rect.height > _canvas.rect.width;
            float width = Mathf.Max(120f, Mathf.Min(720f, _canvas.rect.width * (portrait ? 0.36f : 0.44f) - 24f));
            if (!Mathf.Approximately(width, _width)) { _width = width; _dirty = true; }
            if (_dirty)
            {
                string primary = _exclusive ? "" : !string.IsNullOrEmpty(_connection) ? _connection : _primary;
                string combined = string.IsNullOrEmpty(primary) ? _inspection :
                    string.IsNullOrEmpty(_inspection) ? primary : primary + "\n" + _inspection;
                // Один общий блок; клавиши выделяются одинаково для обоих действий.
                _text.text = System.Text.RegularExpressions.Regex.Replace(combined,
                    @"\[[^\]]+\]", "<color=#69AED8><b>$0</b></color>");
                width = Mathf.Min(width, Mathf.Max(360f, _text.GetPreferredValues(_text.text, Mathf.Infinity, Mathf.Infinity).x + 48f));
                float height = _text.GetPreferredValues(_text.text, width - 48f, Mathf.Infinity).y + 28f;
                _panel.sizeDelta = new Vector2(width, Mathf.Max(60f, height));
                _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(1f, 0f);
                _panel.anchoredPosition = new Vector2(-24f, 24f);
                _dirty = false;
            }
            bool visible = Time.timeScale > 0f &&
                ((!_exclusive && (!string.IsNullOrEmpty(_primary) || !string.IsNullOrEmpty(_connection))) || !string.IsNullOrEmpty(_inspection));
            if (Time.timeScale == 0f) _group.alpha = 0f;
            else _group.alpha = Mathf.MoveTowards(_group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        }
    }
}

