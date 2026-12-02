namespace Laboratory
{
    using UnityEngine;

    public sealed class LabConnectionPort : MonoBehaviour, IInteractable
    {
        private LabConnectionPorts _owner;
        private Renderer _renderer;
        private MaterialPropertyBlock _properties;
        private bool _hover;
        private Vector3 _originalScale;
        public bool IsSuggested => _owner != null && _owner.IsSuggested(this);
        public LabPortKind Kind { get; private set; }
        public string Title { get; private set; }
        public LabKind? Laboratory { get; private set; }
        public bool IsActive => false;

        public void Initialize(LabConnectionPorts owner, LabPortKind kind, string title, LabKind? laboratory, Renderer renderer)
        {
            _owner = owner; Kind = kind; Title = title; Laboratory = laboratory; _renderer = renderer;
            _properties = new MaterialPropertyBlock();
            _originalScale = transform.localScale;
        }

        public void Interact(Transform interactor) { _owner.Activate(this); }
        public void StopInteraction() { }
        public KeyCode GetInteractionKey() => SettingsManager.interactKey;
        public bool BlocksOtherInteraction() => false;
        public void OnHoverEnter() { _hover = true; RefreshColor(); }
        public void OnHoverExit() { _hover = false; RefreshColor(); }
        public string GetInteractionPrompt()
        {
            return Title + " · " + (_owner.IsConnected(Kind) ? "отключить" : IsSuggested ? "подключить сюда" : "выбрать разъём") + "\n" + _owner.Status;
        }

        public void RefreshColor()
        {
            var color = _owner.Pending == this ? new Color32(255, 189, 75, 255) :
                IsSuggested ? new Color32(70, 235, 255, 255) :
                _owner.IsConnected(Kind) ? new Color32(98, 198, 158, 255) : new Color32(114, 161, 191, 255);
            _properties.SetColor("_Color", _hover ? Color.white : color);
            _renderer.SetPropertyBlock(_properties);
            transform.localScale = _originalScale * (IsSuggested ? 1.35f : 1f);
        }
    }
}
