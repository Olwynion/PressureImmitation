using UnityEngine;
using TMPro;

public class ValveController : MonoBehaviour
{
    [Header("Valve Settings")]
    [SerializeField] private float openSpeed = 30f;
    [SerializeField] private float closeSpeed = 30f;
    [SerializeField] private KeyCode openKey = KeyCode.LeftArrow;
    [SerializeField] private KeyCode closeKey = KeyCode.RightArrow;
    
    [Header("Valve Type")]
    [SerializeField] private bool isPipeValve = false;
    [SerializeField] private bool isPumpValve = false;
    
    [Header("Physical Properties")]
    [SerializeField] private float pressureInfluenceMultiplier = 2f;
    [SerializeField] private float valveEfficiency = 0.8f;
    
    [Header("Current State")]
    [SerializeField] private float valvePosition = 0f;
    [SerializeField] private bool isActive = false;
    [SerializeField] private bool isSelected = false;

    [Header("Visual References")]
    [SerializeField] private Transform valveHandle;
    [SerializeField] private TextMeshProUGUI positionText;
    [SerializeField] private SpriteRenderer valveSprite;

    [Header("Collider Settings")]
    [SerializeField] private BoxCollider2D valveCollider;

    [Header("Outline Settings")]
    [SerializeField] private Color outlineColor = Color.yellow;

    private Material originalMaterial;
    private ValveManager valveManager;

    public float ValvePosition => valvePosition;
    public bool IsPipeValve => isPipeValve;
    public bool IsPumpValve => isPumpValve;
    public float PressureInfluenceMultiplier => pressureInfluenceMultiplier;
    public bool IsSelected => isSelected;
    public float ValveEfficiency => valveEfficiency;

    private void Start()
    {
        valveManager = FindObjectOfType<ValveManager>();
        
        if (valveCollider == null)
        {
            valveCollider = GetComponent<BoxCollider2D>();
        }
        
        if (valveSprite == null)
        {
            valveSprite = GetComponent<SpriteRenderer>();
        }
        
        if (valveSprite != null)
        {
            originalMaterial = valveSprite.material;
        }
        
        UpdateVisuals();
    }

    private void Update()
    {
        if (!isActive || !isSelected) return;

        HandleInput();
        UpdateVisuals();
    }

    private void HandleInput()
    {
        if (Input.GetKey(openKey))
        {
            valvePosition = Mathf.Clamp(valvePosition - openSpeed * Time.deltaTime, 0f, 100f);
        }
        else if (Input.GetKey(closeKey))
        {
            valvePosition = Mathf.Clamp(valvePosition + closeSpeed * Time.deltaTime, 0f, 100f);
        }
    }

    private void OnMouseDown()
    {
        if (valveManager != null)
        {
            valveManager.SelectValve(this);
        }
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        isActive = selected;
        
        UpdateOutline(selected);
        UpdateVisuals();
    }

    private void UpdateOutline(bool showOutline)
    {
        if (valveSprite != null)
        {
            valveSprite.color = showOutline ? outlineColor : Color.white;
        }
    }

    private void UpdateVisuals()
    {
        if (valveHandle != null)
        {
            float rotationAngle = Mathf.Lerp(-360f, 0f, valvePosition / 100f);
            valveHandle.localRotation = Quaternion.Euler(0f, 0f, rotationAngle);
        }

        if (positionText != null)
        {
            positionText.text = valvePosition.ToString("F0");
        }
    }

    public bool IsFullyClosed()
    {
        return valvePosition >= 99.9f;
    }

    public bool IsFullyOpen()
    {
        return valvePosition <= 0.1f;
    }

    public float GetOpennessDegree()
    {
        return (100f - valvePosition) / 100f;
    }

    public float GetPressureInfluence()
    {
        return isPipeValve ? pressureInfluenceMultiplier : 1f;
    }

    public float GetPumpEfficiency()
    {
        if (!isPumpValve) return 1f;
        return GetOpennessDegree();
    }

    public float GetCurrentEfficiency()
    {
        float openness = GetOpennessDegree();
        return valveEfficiency * openness;
    }
    
    public float GetClosureDegree()
    {
        // Возвращает 1 когда полностью закрыт, 0 когда полностью открыт
        return valvePosition / 100f;
    }
}