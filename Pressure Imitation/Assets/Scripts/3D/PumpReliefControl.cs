namespace ThreeD
{
    using UnityEngine;

    public sealed class PumpReliefControl : MonoBehaviour, IInteractable
    {
        private ValveController _valve;
        private InteractionSystem _interaction;
        private PlayerController _player;
        private global::Outline _outline;
        private bool _active, _hover;
        public PumpController Pump { get; private set; }
        public bool IsActive => _active;
        public float Opening => _valve == null ? 0 : _valve.GetOpennessDegree();

        public void Initialize(PumpController pump, ValveController valve, InteractionSystem interaction, PlayerController player)
        {
            Pump = pump; _valve = valve; _interaction = interaction; _player = player;
            interaction.RegisterPumpRelief(this);
            pump.SetReliefControl(this);
            _outline = gameObject.AddComponent<global::Outline>();
            _outline.OutlineMode = global::Outline.Mode.OutlineVisible;
            _outline.OutlineColor = new Color32(255, 220, 100, 255);
            _outline.OutlineWidth = 5;
            UpdateHighlight();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (_active && Input.GetKeyDown(KeyCode.Escape)) { StopInteraction(); return; }
            bool heldControl = Pump != null && Pump.IsActive && _interaction.GetActiveInteractable() == Pump;
            if (!_active && !heldControl) return;
            if (_valve == null || _valve.IsActive) return;
            if (Input.GetKey(SettingsManager.valveRotateLeft)) AdjustOpening(Time.deltaTime * 0.5f);
            else if (Input.GetKey(SettingsManager.valveRotateRight)) AdjustOpening(-Time.deltaTime * 0.5f);
            if (Pump.Pressure != null)
            {
                if (Input.GetKeyDown(KeyCode.V)) Pump.Pressure.SetVacuumMode(!Pump.Pressure.VacuumMode);
            }
            _interaction.SetPromptText(GetControlHint(), SettingsManager.interactKey);
        }

        public void AdjustOpening(float delta)
        {
            if (_valve == null) return;
            _valve.SetClosureDegree(1f - Mathf.Clamp01(Opening + delta));
        }

        public string GetControlHint() => (_active ? "закончить настройку" : "положить помпу") + " · Клапан сброса: открыт на " + Mathf.RoundToInt(Opening * 100) +
            "% · [" + SettingsManager.valveRotateLeft + "] открыть / сбрасывать · [" + SettingsManager.valveRotateRight +
            "] закрыть" + (_active ? " · [Esc] выйти" : " · [" + SettingsManager.pumpKey + "] качать") +
            (Pump.Pressure != null && Pump.Pressure.SupportsVacuum ?
                " · [V] " + (Pump.Pressure.VacuumMode ? "вакуум" : "давление") : "");

        public void Interact(Transform interactor)
        {
            if (_active) { StopInteraction(); return; }
            if (_valve == null) return;
            _valve.StopInteraction();
            _active = true;
            _interaction.StartCurrentAction(this);
            if (_player != null) _player.ForceCursorLock(false);
            UpdateHighlight();
            _interaction.SetPromptText(GetControlHint(), GetInteractionKey());
        }

        public void StopInteraction()
        {
            if (!_active) return;
            _active = false; UpdateHighlight(); _interaction.EndAction(this);
            if (_player != null) _player.ForceCursorLock(!_interaction.IsActionActive());
        }

        public KeyCode GetInteractionKey() => SettingsManager.interactKey;
        public bool BlocksOtherInteraction() => false;
        public string GetInteractionPrompt() => "клапан сброса помпы · [" + SettingsManager.valveRotateLeft + "] открыть · [" + SettingsManager.valveRotateRight + "] закрыть";
        public void OnHoverEnter() { _hover = true; UpdateHighlight(); }
        public void OnHoverExit() { _hover = false; UpdateHighlight(); }
        private void UpdateHighlight() { if (_outline != null) _outline.enabled = _hover || _active; }
    }
}
