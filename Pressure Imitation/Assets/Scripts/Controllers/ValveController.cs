using UnityEngine;
using TMPro;

public class ValveController : MonoBehaviour, IInteractable
{
    [Header("Valve Settings")]
    [SerializeField] private float rotationSpeed = 50f;
    [SerializeField] private KeyCode rotateLeftKey = KeyCode.Q;
    [SerializeField] private KeyCode rotateRightKey = KeyCode.R;
    
    [Header("Interaction Settings")]
    [SerializeField] private KeyCode interactionKey = KeyCode.E;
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
    [SerializeField] private Renderer valveRenderer;

    [Header("Outline Settings")]
    [SerializeField] private Color outlineColor = Color.yellow;
    [SerializeField] private Color activeColor = Color.green;
    [SerializeField] private Color selectedColor = Color.cyan;
    
    private ValveManager valveManager;
    private InteractionSystem interactionSystem;
    private MaterialPropertyBlock _propBlock;
    private Color _currentColor;
    private bool isInteracting = false;
    private bool isHovered = false;
    private bool isSelected = false;
    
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
        
        if (valveRenderer == null)
        {
            valveRenderer = GetComponent<MeshRenderer>();
            if (valveRenderer == null)
                valveRenderer = GetComponentInChildren<MeshRenderer>();
        }
        
        if (valveRenderer != null)
        {
            _propBlock = new MaterialPropertyBlock();
            valveRenderer.GetPropertyBlock(_propBlock);
            _currentColor = valveRenderer.sharedMaterial.color;
        }
        
        UpdateVisuals();
    }
    
    void Update()
    {
        if (isInteracting)
            HandleRotationInput();
        
        UpdateVisuals();
    }
    
    private void HandleRotationInput()
    {
        if (Input.GetKey(rotateLeftKey))
            valvePosition = Mathf.Clamp(valvePosition - rotationSpeed * Time.deltaTime, 0f, 100f);
        else if (Input.GetKey(rotateRightKey))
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
        return interactionKey;
    }
    
    public bool BlocksOtherInteraction()
    {
        return blocksOtherInteraction;
    }
    
    private void EnterInteractionMode()
    {
        isInteracting = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UpdateVisualFeedback();
        
        if (interactionSystem != null)
            interactionSystem.StartCurrentAction(this);
        
        Debug.Log($"Вентиль {gameObject.name}: вход в режим");
    }
    
    private void ExitInteractionMode()
    {
        isInteracting = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        UpdateVisualFeedback();
        
        if (interactionSystem != null)
            interactionSystem.EndCurrentAction();
        
        Debug.Log($"Вентиль {gameObject.name}: выход из режима");
    }
    
    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateVisualFeedback();
    }
    
    public void OnHoverEnter()
    {
        if (isInteracting) return;
        isHovered = true;
        UpdateVisualFeedback();
    }
    
    public void OnHoverExit()
    {
        if (isInteracting) return;
        isHovered = false;
        UpdateVisualFeedback();
    }
    
    private void UpdateVisualFeedback()
    {
        if (valveRenderer == null || _propBlock == null) return;
        
        Color targetColor = _currentColor;
        if (isInteracting)
            targetColor = activeColor;
        else if (isSelected)
            targetColor = selectedColor;
        else if (isHovered)
            targetColor = outlineColor;
        
        _propBlock.SetColor("_Color", targetColor);
        valveRenderer.SetPropertyBlock(_propBlock);
    }
    
    private void UpdateVisuals()
    {
        if (valveHandle != null)
        {
            float targetAngle = Mathf.Lerp(0f, -360f, valvePosition / 100f);
            currentRotationAngle = Mathf.Lerp(currentRotationAngle, targetAngle, Time.deltaTime * 5f);
            valveHandle.localRotation = Quaternion.Euler(currentRotationAngle, 0f, 0f);
        }
        
        if (positionText != null)
        {
            positionText.text = Mathf.RoundToInt(valvePosition).ToString();
            positionText.gameObject.SetActive(isHovered || isInteracting || isSelected);
        }
    }
    
    public string GetInteractionPrompt()
    {
        if (isInteracting)
            return $"Выйти (Esc) | {rotateLeftKey}: открыть, {rotateRightKey}: закрыть";
        return $"{interactionPrompt} ({interactionKey}) - позиция {Mathf.RoundToInt(valvePosition)}%";
    }
    
    public float GetClosureDegree() => valvePosition / 100f;
    public bool IsFullyClosed() => valvePosition >= 99.9f;
    public bool IsFullyOpen() => valvePosition <= 0.1f;
    public float GetOpennessDegree() => (100f - valvePosition) / 100f;
    public float GetPressureInfluence() => isPipeValve ? pressureInfluenceMultiplier : 1f;
    public float GetPumpEfficiency() => !isPumpValve ? 1f : GetOpennessDegree();
    public float GetCurrentEfficiency() => valveEfficiency * GetOpennessDegree();
}