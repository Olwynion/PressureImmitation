using UnityEngine;
using TMPro;

public class ValveController : MonoBehaviour, IInteractable
{
    [Header("Valve Settings")]
    [SerializeField] private float rotationSpeed = 50f;
    [SerializeField] private KeyCode rotateLeftKey = KeyCode.Q;
    [SerializeField] private KeyCode rotateRightKey = KeyCode.E;
    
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
    
    private Material originalMaterial;
    private bool isInteracting = false;
    private bool isHovered = false;
    private bool isSelected = false;
    private InteractionSystem interactionSystem;
    
    public float ValvePosition => valvePosition;
    public bool IsPipeValve => isPipeValve;
    public bool IsPumpValve => isPumpValve;
    public float PressureInfluenceMultiplier => pressureInfluenceMultiplier;
    
    private void Start()
    {
        if (valveRenderer == null)
        {
            valveRenderer = GetComponent<MeshRenderer>();
            if (valveRenderer == null)
                valveRenderer = GetComponentInChildren<MeshRenderer>();
        }
        
        if (valveRenderer != null)
            originalMaterial = valveRenderer.material;
        
        interactionSystem = FindObjectOfType<InteractionSystem>();
        
        // ВАЖНО: UI скрыт по умолчанию
        if (positionText != null)
            positionText.gameObject.SetActive(false);
        
        UpdateVisuals();
    }
    
    void Update()
    {
        if (isInteracting)
        {
            HandleRotationInput();
        }
        
        UpdateVisuals();
    }
    
    private void HandleRotationInput()
    {
        float previousPosition = valvePosition;
        
        if (Input.GetKey(rotateLeftKey))
        {
            valvePosition = Mathf.Clamp(valvePosition - rotationSpeed * Time.deltaTime, 0f, 100f);
        }
        else if (Input.GetKey(rotateRightKey))
        {
            valvePosition = Mathf.Clamp(valvePosition + rotationSpeed * Time.deltaTime, 0f, 100f);
        }
        
        if (previousPosition != valvePosition)
        {
            Debug.Log($"Вентиль {gameObject.name}: позиция {valvePosition:F1}%");
        }
        
        // Выход по Escape
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            StopInteraction();
        }
    }
    
    public void Interact(Transform interactor)
    {
        Debug.Log($"ValveController Interact вызван, isInteracting={isInteracting}");
        
        if (!isInteracting)
        {
            EnterInteractionMode();
        }
        else
        {
            ExitInteractionMode();
        }
    }
    
    public void StopInteraction()
    {
        Debug.Log($"ValveController StopInteraction вызван");
        if (isInteracting)
        {
            ExitInteractionMode();
        }
    }
    
    private void EnterInteractionMode()
    {
        Debug.Log($"Вентиль {gameObject.name}: ВХОД в режим");
        isInteracting = true;
        
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        
        if (positionText != null)
            positionText.gameObject.SetActive(true);
        
        UpdateVisualFeedback();
        
        if (interactionSystem != null)
            interactionSystem.StartCurrentAction(this);
    }
    
    private void ExitInteractionMode()
    {
        Debug.Log($"Вентиль {gameObject.name}: ВЫХОД из режима");
        isInteracting = false;
        
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        if (positionText != null)
            positionText.gameObject.SetActive(isHovered || isSelected);
        
        UpdateVisualFeedback();
        
        if (interactionSystem != null)
            interactionSystem.EndCurrentAction();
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
        
        if (positionText != null && !isInteracting)
            positionText.gameObject.SetActive(true);
    }
    
    public void OnHoverExit()
    {
        if (isInteracting) return;
        isHovered = false;
        UpdateVisualFeedback();
        
        if (positionText != null && !isInteracting && !isSelected)
            positionText.gameObject.SetActive(false);
    }
    
    private void UpdateVisualFeedback()
    {
        if (valveRenderer == null) return;
        
        if (isInteracting)
            valveRenderer.material.color = activeColor;
        else if (isSelected)
            valveRenderer.material.color = Color.cyan;
        else if (isHovered)
            valveRenderer.material.color = outlineColor;
        else
            valveRenderer.material = originalMaterial;
    }
    
    private void UpdateVisuals()
    {
        if (valveHandle != null)
        {
            float targetAngle = Mathf.Lerp(0f, -360f, valvePosition / 100f);
            currentRotationAngle = Mathf.Lerp(currentRotationAngle, targetAngle, Time.deltaTime * 10f);
            valveHandle.localRotation = Quaternion.Euler(currentRotationAngle, 0f, 0f);
        }
        
        if (positionText != null)
        {
            positionText.text = Mathf.RoundToInt(valvePosition).ToString();
        }
    }
    
    public string GetInteractionPrompt()
    {
        return $"использовать вентиль (E) - позиция {Mathf.RoundToInt(valvePosition)}%";
    }
    
    public float GetClosureDegree() => valvePosition / 100f;
    public bool IsFullyClosed() => valvePosition >= 99.9f;
    public bool IsFullyOpen() => valvePosition <= 0.1f;
    public float GetOpennessDegree() => (100f - valvePosition) / 100f;
    public float GetPressureInfluence() => isPipeValve ? pressureInfluenceMultiplier : 1f;
    public float GetPumpEfficiency() => !isPumpValve ? 1f : GetOpennessDegree();
    public float GetCurrentEfficiency() => valveEfficiency * GetOpennessDegree();
}