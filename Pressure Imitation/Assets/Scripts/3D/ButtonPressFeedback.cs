using UnityEngine;
using UnityEngine.EventSystems;

namespace ThreeD
{
    public class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private Transform _visualKey;
        private Renderer _keyRenderer;
        private MaterialPropertyBlock _restProperties;
        private MaterialPropertyBlock _pressedProperties;
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (_visualKey == null || !_visualKey.TryGetComponent(out _keyRenderer))
                return;

            _restProperties = new MaterialPropertyBlock();
            _pressedProperties = new MaterialPropertyBlock();
            _keyRenderer.GetPropertyBlock(_restProperties);
            _keyRenderer.GetPropertyBlock(_pressedProperties);
            var material = _keyRenderer.sharedMaterial;
            if (material != null && material.HasProperty(ColorProperty))
            {
                var color = _restProperties.HasColor(ColorProperty)
                    ? _restProperties.GetColor(ColorProperty) : material.GetColor(ColorProperty);
                _pressedProperties.SetColor(ColorProperty, new Color(color.r * 0.78f, color.g * 0.78f, color.b * 0.78f, color.a));
            }
        }

        // Геометрия и область нажатия неподвижны: подписи являются частью меша.
        public void OnPointerDown(PointerEventData data)
        {
            if (_keyRenderer != null)
                _keyRenderer.SetPropertyBlock(_pressedProperties);
        }

        public void OnPointerUp(PointerEventData data) { RestoreAppearance(); }
        public void OnPointerExit(PointerEventData data) { RestoreAppearance(); }
        private void OnDisable() { RestoreAppearance(); }

        private void RestoreAppearance()
        {
            if (_keyRenderer != null)
                _keyRenderer.SetPropertyBlock(_restProperties);
        }
    }
}
