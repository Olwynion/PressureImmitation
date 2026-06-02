using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsPanel : MonoBehaviour
{
    [Header("Sliders")]
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TextMeshProUGUI sensitivityLabel;
    [SerializeField] private TextMeshProUGUI volumeLabel;

    private TextMeshProUGUI[] _keyButtonTexts;
    private string[] _keyNames = new string[] { "Interact", "Pump", "IKSU", "ValveLeft", "ValveRight" };
    private TextMeshProUGUI _waitingForKeyLabel;
    private int _waitingForKeyIndex = -1;
    private bool _waitingForKey = false;
    private PauseMenu _pauseMenu;
    private MainMenu _mainMenu;

    private void Awake()
    {
        _keyButtonTexts = new TextMeshProUGUI[5];
        for (int i = 0; i < 5; i++)
        {
            var row = transform.Find(_keyNames[i] + "Row");
            if (row != null)
            {
                var btn = row.Find("KeyButton");
                if (btn != null)
                {
                    _keyButtonTexts[i] = btn.Find("Text")?.GetComponent<TextMeshProUGUI>();
                    var captured = _keyNames[i];
                    btn.GetComponent<Button>().onClick.AddListener(() => OnStartKeyRebind(captured));
                }
            }
        }

        var saveBtn = transform.Find("SaveButton")?.GetComponent<Button>();
        if (saveBtn != null) saveBtn.onClick.AddListener(OnSave);

        var resetBtn = transform.Find("ResetButton")?.GetComponent<Button>();
        if (resetBtn != null) resetBtn.onClick.AddListener(OnResetDefaults);

        var backBtn = transform.Find("BackButton")?.GetComponent<Button>();
        if (backBtn != null) backBtn.onClick.AddListener(OnCloseSettings);

        if (sensitivitySlider != null)
            sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
        if (volumeSlider != null)
            volumeSlider.onValueChanged.AddListener(OnVolumeChanged);

        _pauseMenu = GetComponentInParent<PauseMenu>();
        if (_pauseMenu == null)
            _mainMenu = GetComponentInParent<MainMenu>();
    }

    private void OnEnable()
    {
        LoadSettingsToUI();
    }

    private void OnDisable()
    {
        _waitingForKey = false;
        _waitingForKeyIndex = -1;
    }

    private void OnGUI()
    {
        if (_waitingForKey && Event.current.isKey && Event.current.keyCode != KeyCode.None)
        {
            if (Event.current.keyCode == KeyCode.Escape)
            {
                _waitingForKey = false;
                _waitingForKeyIndex = -1;
                UpdateKeyLabels();
                Event.current.Use();
                return;
            }

            AssignKey(_waitingForKeyIndex, Event.current.keyCode);
            _waitingForKey = false;
            _waitingForKeyIndex = -1;
            Event.current.Use();
        }
    }

    private void LoadSettingsToUI()
    {
        if (sensitivitySlider != null) sensitivitySlider.value = SettingsManager.mouseSensitivity;
        if (volumeSlider != null) volumeSlider.value = SettingsManager.soundVolume;
        UpdateSensitivityLabel(SettingsManager.mouseSensitivity);
        UpdateVolumeLabel(SettingsManager.soundVolume);
        UpdateKeyLabels();
    }

    public void OnSensitivityChanged(float value)
    {
        SettingsManager.mouseSensitivity = value;
        UpdateSensitivityLabel(value);
    }

    public void OnVolumeChanged(float value)
    {
        SettingsManager.soundVolume = value;
        AudioListener.volume = value;
        UpdateVolumeLabel(value);
    }

    public void OnStartKeyRebind(string keyName)
    {
        if (_waitingForKey) return;

        for (int i = 0; i < 5; i++)
        {
            if (_keyNames[i] == keyName)
            {
                _waitingForKeyIndex = i;
                _waitingForKeyLabel = _keyButtonTexts[i];
                break;
            }
        }

        if (_waitingForKeyLabel == null) return;

        _waitingForKey = true;
        _waitingForKeyLabel.text = "...";
    }

    private void AssignKey(int index, KeyCode key)
    {
        switch (index)
        {
            case 0: SettingsManager.interactKey = key; break;
            case 1: SettingsManager.pumpKey = key; break;
            case 2: SettingsManager.iksuKey = key; break;
            case 3: SettingsManager.valveRotateLeft = key; break;
            case 4: SettingsManager.valveRotateRight = key; break;
        }

        _waitingForKeyLabel = null;
        UpdateKeyLabels();
    }

    public void OnSave()
    {
        SettingsManager.Save();
    }

    public void OnResetDefaults()
    {
        SettingsManager.ResetToDefaults();
        LoadSettingsToUI();
    }

    public void OnCloseSettings()
    {
        if (_pauseMenu != null)
            _pauseMenu.OnCloseSettings();
        else if (_mainMenu != null)
            _mainMenu.OnCloseSettings();
    }

    private void UpdateSensitivityLabel(float value)
    {
        if (sensitivityLabel != null)
            sensitivityLabel.text = $"Чувствительность: {value:F1}";
    }

    private void UpdateVolumeLabel(float value)
    {
        if (volumeLabel != null)
            volumeLabel.text = $"Громкость: {Mathf.RoundToInt(value * 100)}%";
    }

    private void UpdateKeyLabels()
    {
        if (_keyButtonTexts == null) return;
        KeyCode[] keys = new KeyCode[] {
            SettingsManager.interactKey, SettingsManager.pumpKey, SettingsManager.iksuKey,
            SettingsManager.valveRotateLeft, SettingsManager.valveRotateRight
        };
        for (int i = 0; i < 5; i++)
        {
            if (_keyButtonTexts[i] != null)
                _keyButtonTexts[i].text = keys[i].ToString();
        }
    }
}
