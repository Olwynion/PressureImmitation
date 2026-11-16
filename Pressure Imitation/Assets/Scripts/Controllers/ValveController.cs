using UnityEngine;
using TMPro;

public class ValveController : MonoBehaviour, IInteractable
{
    [Header("Valve Settings")]
    [SerializeField] private float rotationSpeed = 50f;
    
    [Header("Interaction Settings")]
    [SerializeField] private string interactionPrompt = "использовать вентиль";
    [SerializeField] private bool blocksOtherInteraction = false;
    
    [Header("Valve Type")]
    [SerializeField] private bool isPipeValve = false;
    [SerializeField] private bool isPumpValve = false;
    
    [Header("Physical Properties")]
    [SerializeField] private float pressureInfluenceMultiplier = 2f;
    [SerializeField] private float valveEfficiency = 0.8f;
    
    [Header("Current State")]
    [SerializeField] private float valvePosition = 0f;
    [SerializeField] private float currentRotationAngle = 0f;

    [Header("Visual References")]
    [SerializeField] private Transform valveHandle;
    [SerializeField] private TextMeshProUGUI positionText;

    [Header("Outline")]
    [SerializeField] private Outline outline;
    
    private ValveManager valveManager;
    private InteractionSystem interactionSystem;
    private bool isInteracting = false;
    private bool isHovered = false;
    private bool isSelected = false;
    private int _displayedPosition = -1;
    private Quaternion _initialHandleRotation;
    private float _promptTimer;
    
    private bool _laboratoryBranch, _laboratoryLocked, _visualOriginSet;
    public bool IsLaboratoryBranch => _laboratoryBranch;
    public bool IsLaboratoryLocked => _laboratoryLocked;
    public void SetClosureDegree(float closure) { valvePosition = _laboratoryLocked ? 100f : Mathf.Clamp01(closure) * 100f; }
    public void ConfigureLaboratoryBranch(Transform handle)
    {
        _laboratoryBranch = true;
        valveHandle = handle;
        if (!_visualOriginSet)
        {
            _initialHandleRotation = handle.localRotation * Quaternion.Inverse(Quaternion.Euler(currentRotationAngle, 0f, 0f));
            _visualOriginSet = true;
        }
    }
    public void SetLaboratoryIsolation(bool locked)
    {
        _laboratoryLocked = locked;
        if (locked)
        {
            SetClosureDegree(1f);
            isHovered = false;
            isSelected = false;
            StopInteraction();
        }
        UpdateVisualFeedback();
        if (positionText != null && locked) positionText.gameObject.SetActive(false);
    }
    public float ValvePosition => valvePosition;
    public bool IsPipeValve => isPipeValve;
    public bool IsPumpValve => isPumpValve;
    public float PressureInfluenceMultiplier => pressureInfluenceMultiplier;
    public bool IsSelected => isSelected;
    public bool IsActive => isInteracting;
    
    private void Start()
    {
        valveManager = FindObjectOfType<ValveManager>();
        interactionSystem = FindObjectOfType<InteractionSystem>();

        if (outline == null)
            outline = GetComponent<Outline>();

        if (outline == null)
            outline = gameObject.AddComponent<Outline>();
        // Подсветка видимых поверхностей: корпус ИКСУ и другие предметы перекрывают контур.
        outline.OutlineMode = Outline.Mode.OutlineVisible;
        UpdateVisualFeedback();

        if (valveHandle != null && !_visualOriginSet)
            _initialHandleRotation = valveHandle.localRotation * Quaternion.Inverse(Quaternion.Euler(currentRotationAngle, 0f, 0f));
        UpdateVisuals();
    }
    
    void Update()
    {
        if (isInteracting)
        {
            HandleRotationInput();
            _promptTimer -= Time.deltaTime;
            if (_promptTimer <= 0f) { UpdatePrompt(); _promptTimer = 0.1f; }
        }

        UpdateVisuals();
    }
    
    private void HandleRotationInput()
    {
        if (_laboratoryLocked) return;
        if (Input.GetKey(SettingsManager.valveRotateLeft))
        {
            valvePosition = Mathf.Clamp(valvePosition - rotationSpeed * Time.deltaTime, 0f, 100f);
        }
        else if (Input.GetKey(SettingsManager.valveRotateRight))
            valvePosition = Mathf.Clamp(valvePosition + rotationSpeed * Time.deltaTime, 0f, 100f);
        
        if (Input.GetKeyDown(KeyCode.Escape))
            StopInteraction();
    }
    
    public void Interact(Transform interactor)
    {
        if (!isInteracting)
            EnterInteractionMode();
        else
            ExitInteractionMode();
    }
    
    public void StopInteraction()
    {
        if (isInteracting)
            ExitInteractionMode();
    }
    
    public KeyCode GetInteractionKey()
    {
        return SettingsManager.interactKey;
    }
    
    public bool BlocksOtherInteraction()
    {
        return blocksOtherInteraction;
    }
    
    private void EnterInteractionMode()
    {
        if (_laboratoryLocked) return;
        isInteracting = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UpdateVisualFeedback();

        if (interactionSystem != null)
        {
            interactionSystem.StartCurrentAction(this);
            interactionSystem.SetPromptText(
                $"вентиль {Mathf.RoundToInt(valvePosition)}% | {SettingsManager.valveRotateLeft}:откр, {SettingsManager.valveRotateRight}:закр | Esc:выход",
                GetInteractionKey());
        }

        Debug.Log($"Вентиль {gameObject.name}: вход в режим");
    }
    
    private void ExitInteractionMode()
    {
        isInteracting = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        UpdateVisualFeedback();
        
        if (interactionSystem != null)
            interactionSystem.EndAction(this);
        
        Debug.Log($"Вентиль {gameObject.name}: выход из режима");
    }
    
    public void SetSelected(bool selected)
    {
        isSelected = selected && !_laboratoryLocked;
        UpdateVisualFeedback();
    }
    
    public void OnHoverEnter()
    {
        if (isInteracting || _laboratoryLocked) return;
        isHovered = true;
        UpdateVisualFeedback();
    }
    
    public void OnHoverExit()
    {
        isHovered = false;
        UpdateVisualFeedback();
    }
    
    private void UpdateVisualFeedback()
    {
        if (outline == null) return;
        outline.OutlineMode = Outline.Mode.OutlineVisible;

        if (!_laboratoryLocked && (isHovered || isInteracting || isSelected))
        {
            outline.enabled = true;
            outline.OutlineColor = Color.green;
            outline.OutlineWidth = 5f;
        }
        else
        {
            outline.enabled = false;
        }
    }

    private void UpdatePrompt()
    {
        if (interactionSystem != null)
        {
            interactionSystem.SetPromptText(
                $"вентиль {Mathf.RoundToInt(valvePosition)}% | {SettingsManager.valveRotateLeft}:откр, {SettingsManager.valveRotateRight}:закр | Esc:выход",
                GetInteractionKey());
        }
    }
    
    private void UpdateVisuals()
    {
        if (valveHandle != null)
        {
            float targetAngle = Mathf.Lerp(0f, -360f, valvePosition / 100f);
            currentRotationAngle = Mathf.Lerp(currentRotationAngle, targetAngle, Time.deltaTime * 5f);
            valveHandle.localRotation = _initialHandleRotation * Quaternion.Euler(currentRotationAngle, 0f, 0f);
        }
        
        if (positionText != null)
        {
            int position = Mathf.RoundToInt(valvePosition);
            if (position != _displayedPosition)
            {
                _displayedPosition = position;
                positionText.text = position.ToString();
            }
            bool visible = isHovered || isInteracting || isSelected;
            if (positionText.gameObject.activeSelf != visible) positionText.gameObject.SetActive(visible);
        }
    }
    
    public string GetInteractionPrompt()
    {
        if (_laboratoryLocked) return "Ветвь закрыта автоматически: прибор не участвует в выбранной ЛР";
        if (isInteracting)
            return $"вентиль {Mathf.RoundToInt(valvePosition)}% | {SettingsManager.valveRotateLeft}:откр, {SettingsManager.valveRotateRight}:закр | Esc:выход";
        return $"{interactionPrompt} ({SettingsManager.interactKey}) - позиция {Mathf.RoundToInt(valvePosition)}%";
    }
    
    public float GetClosureDegree() => valvePosition / 100f;
    public bool IsFullyClosed() => valvePosition >= 99.9f;
    public bool IsFullyOpen() => valvePosition <= 0.1f;
    public float GetOpennessDegree() => (100f - valvePosition) / 100f;
    public float GetPressureInfluence() => isPipeValve ? pressureInfluenceMultiplier : 1f;
    public float GetPumpEfficiency() => !isPumpValve ? 1f : GetOpennessDegree();
    public float GetCurrentEfficiency() => valveEfficiency * GetOpennessDegree();
}
