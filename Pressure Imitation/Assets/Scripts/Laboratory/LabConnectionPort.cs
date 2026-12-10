namespace Laboratory
{
    using TMPro;
    using UnityEngine;
    using UnityEngine.UI;

    public sealed class LabConnectionPort : MonoBehaviour, IInteractable
    {
        private LabConnectionPorts _owner;
        private Renderer _renderer;
        private MaterialPropertyBlock _properties;
        private bool _hover, _hasColor;
        private Color _lastColor;
        private Transform _host;
        private Camera _camera;
        private RectTransform _label;
        private readonly RaycastHit[] _visibilityHits = new RaycastHit[32];
        public bool IsSuggested => _owner != null && _owner.IsSuggested(this);
        public LabPortKind Kind { get; private set; }
        public string Title { get; private set; }
        public LabKind? Laboratory { get; private set; }
        public bool IsActive => false;

        public void Initialize(LabConnectionPorts owner, LabPortKind kind, string title, LabKind? laboratory,
            Renderer renderer, TMP_FontAsset font = null)
        {
            _owner = owner; Kind = kind; Title = title; Laboratory = laboratory; _renderer = renderer;
            _properties = new MaterialPropertyBlock();
            _camera = Camera.main;
            if (transform.parent != null)
            {
                var pump = transform.parent.GetComponentInParent<PumpController>();
                var iksu = transform.parent.GetComponentInParent<IKSU_260>();
                _host = pump != null ? pump.transform : iksu != null ? iksu.transform : null;
            }
            if (font != null) CreateLabel(font);
        }

        public bool CanBeSeenFrom(Vector3 origin)
        {
            var delta = transform.position - origin;
            float distance = delta.magnitude;
            if (distance < .001f) return true;
            int count = Physics.RaycastNonAlloc(origin, delta / distance, _visibilityHits, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count == _visibilityHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var hit = _visibilityHits[i].collider;
                if (hit.GetComponent<LabConnectionPort>() != null) continue;
                if (_host != null && hit.transform.IsChildOf(_host)) continue;
                return false;
            }
            return true;
        }

        public void Interact(Transform interactor) { _owner.Activate(this); }
        public void StopInteraction() { }
        public KeyCode GetInteractionKey() => SettingsManager.interactKey;
        public bool BlocksOtherInteraction() => false;
        public void OnHoverEnter() { _hover = true; RefreshColor(); }
        public void OnHoverExit() { _hover = false; RefreshColor(); }
        public string GetInteractionPrompt()
        {
            return Title + " · " + (_owner.IsConnected(Kind) ? "отключить" :
                _owner.Pending == this ? "отменить выбор" : IsSuggested ? "подключить сюда" : "выбрать разъём") + (_owner.Pending != null ? "\n" + _owner.Status : "");
        }

        public void RefreshColor()
        {
            var color = _owner.Pending == this ? new Color32(255, 189, 75, 255) :
                IsSuggested || _owner.IsNextStep(this) ? new Color32(70, 235, 255, 255) :
                _owner.IsConnected(Kind) ? new Color32(98, 198, 158, 255) : new Color32(114, 161, 191, 255);
            Color ink = _hover ? Color.white : color;
            if (_hasColor && ink == _lastColor) return;
            _hasColor = true; _lastColor = ink;
            _properties.SetColor("_Color", ink);
            _renderer.SetPropertyBlock(_properties);
        }

        private void CreateLabel(TMP_FontAsset font)
        {
            var go = new GameObject("Connector label", typeof(RectTransform), typeof(Canvas));
            _label = go.GetComponent<RectTransform>();
            _label.SetParent(transform, false);
            _label.sizeDelta = new Vector2(220, 32);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var panel = new GameObject("Background", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_label, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            panel.GetComponent<Image>().color = new Color32(20, 32, 40, 240);
            panel.GetComponent<Image>().raycastTarget = false;
            var textGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(_label, false);
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.font = font; text.fontSize = 17; text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
            text.enableWordWrapping = false; text.enableAutoSizing = true; text.fontSizeMin = 12; text.fontSizeMax = 17;
            text.text = Kind switch
            {
                LabPortKind.Pump => "Помпа · шланг",
                LabPortKind.Collector => "Коллектор · шланг",
                LabPortKind.Reference => "ПДЭ · цифровой выход",
                LabPortKind.Interface => "ИКСУ · Инт",
                LabPortKind.Current => "ИКСУ · вход мА",
                _ => Laboratory == LabKind.Vacuum77 ? "ПД-3 · выход 4–20 мА" : "ПД-4 · выход 4–20 мА"
            };
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(8, 2); text.rectTransform.offsetMax = new Vector2(-8, -2);
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            var delta = transform.position - _camera.transform.position;
            float distance = delta.magnitude;
            bool visible = _owner.MarkersVisible && _owner.IsRelevant(this) && distance <= 35f &&
                Vector3.Dot(delta, _camera.transform.forward) > 0 && CanBeSeenFrom(_camera.transform.position);
            _renderer.enabled = visible;
            if (visible) RefreshColor();
            if (_renderer.transform != transform)
            {
                float worldPerPixel = 2f * distance * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * .5f) / Mathf.Max(1, _camera.pixelHeight);
                var surface = transform.position - delta.normalized * .22f;
                _renderer.transform.position = surface;
                _renderer.transform.rotation = _camera.transform.rotation;
                float size = Mathf.Clamp(worldPerPixel * (_hover || IsSuggested ? 150f : 120f), .45f, 2f);
                _renderer.transform.localScale = Vector3.one * size;
                if (_label != null)
                {
                    _label.gameObject.SetActive(visible && (_hover || _owner.Pending == this || IsSuggested || _owner.IsNextStep(this)));
                    _label.rotation = _camera.transform.rotation;
                    _label.localScale = Vector3.one * worldPerPixel;
                    float side = Kind == LabPortKind.Interface ? 105f : Kind == LabPortKind.Current ? -105f : 0f;
                    _label.position = surface + _camera.transform.up * (32f * worldPerPixel) + _camera.transform.right * (side * worldPerPixel);
                }
            }
        }
    }
}
