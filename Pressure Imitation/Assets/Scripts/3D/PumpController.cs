using UnityEngine;
using System.Collections;
using TMPro;

public class PumpController : MonoBehaviour, IInteractable
{
    [Header("Pump Settings")]
    [SerializeField] private float pumpSpeed = 1f;
    [SerializeField] private KeyCode pumpKey = KeyCode.Space;
    
    [Header("Interaction Settings")]
    [SerializeField] private KeyCode interactionKey = KeyCode.E;
    [SerializeField] private string interactionPrompt = "использовать помпу";
    [SerializeField] private bool blocksOtherInteraction = false;
    
    [Header("Required References")]
    [SerializeField] private PressureController pressureController;
    
    [Header("Legs Settings")]
    [SerializeField] private Transform[] pumpLegs;
    [SerializeField] private float legPressDistance = 0.1f;
    
    [Header("Visual Feedback")]
    [SerializeField] private Renderer pumpRenderer;
    [SerializeField] private Color hoverColor = Color.yellow;
    [SerializeField] private Color activeColor = Color.green;
    [SerializeField] private Color pumpingColor = Color.red;
    
    [Header("Audio")]
    [SerializeField] private AudioClip pumpSound;
    [SerializeField] private float pumpSoundVolume = 0.7f;
    
    [Header("Current State")]
    [SerializeField] private bool isInteracting = false;
    [SerializeField] private int currentLegIndex = 0;
    [SerializeField] private bool isPumping = false;
    
    [Header("UI")]
    [SerializeField] private TextMeshProUGUI positionText;
    
    private MaterialPropertyBlock _pumpPropBlock;
    private Color _pumpDefaultColor;
    private bool isHovered = false;
    private bool isSelected = false;
    private InteractionSystem interactionSystem;
    private AudioSource audioSource;
    private Vector3[] originalLegPositions;
    private Coroutine pumpCoroutine;
    
    public bool IsInteracting => isInteracting;
    public bool IsActive => isInteracting;
    
    private void Start()
    {
        if (pumpRenderer == null)
            pumpRenderer = GetComponent<MeshRenderer>();
        
        if (pumpRenderer != null)
        {
            _pumpPropBlock = new MaterialPropertyBlock();
            pumpRenderer.GetPropertyBlock(_pumpPropBlock);
            _pumpDefaultColor = pumpRenderer.sharedMaterial.color;
        }
        
        interactionSystem = FindObjectOfType<InteractionSystem>();
        
        if (pressureController == null)
        {
            pressureController = FindObjectOfType<PressureController>();
            Debug.Log($"PressureController найден: {(pressureController != null ? "ДА" : "НЕТ")}");
        }
        
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        
        if (pumpLegs != null && pumpLegs.Length > 0)
        {
            originalLegPositions = new Vector3[pumpLegs.Length];
            for (int i = 0; i < pumpLegs.Length; i++)
            {
                if (pumpLegs[i] != null)
                    originalLegPositions[i] = pumpLegs[i].localPosition;
            }
        }
        
        if (positionText != null)
            positionText.gameObject.SetActive(false);
    }
    
    private void Update()
    {
        if (isInteracting && !isPumping)
        {
            CheckLegInteraction();
            HandlePumpInput();
        }
        
        UpdateVisuals();
    }
    
    private void CheckLegInteraction()
    {
        if (pumpLegs == null || pumpLegs.Length == 0) return;
        
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;
                
            if (Physics.Raycast(ray, out hit, 10f))
            {
                for (int i = 0; i < pumpLegs.Length; i++)
                {
                    if (pumpLegs[i] != null && hit.transform == pumpLegs[i])
                    {
                        StartPumping(i);
                        break;
                    }
                }
            }
        }
    }
    
    private void HandlePumpInput()
    {
        if (Input.GetKeyDown(pumpKey))
        {
            Debug.Log($"Нажата клавиша {pumpKey} для качания");
            StartPumping(currentLegIndex);
        }
        
        if (Input.GetKeyDown(KeyCode.Tab) && pumpLegs != null && pumpLegs.Length > 1)
        {
            currentLegIndex = (currentLegIndex + 1) % pumpLegs.Length;
            ShowLegHint();
        }
    }
    
    private void StartPumping(int legIndex)
    {
        if (isPumping) return;
        if (pumpLegs != null && pumpLegs.Length > 0 && legIndex >= pumpLegs.Length) return;
        
        if (pumpCoroutine != null)
            StopCoroutine(pumpCoroutine);
        
        pumpCoroutine = StartCoroutine(PumpLeg(legIndex));
    }
    
    private IEnumerator PumpLeg(int legIndex)
    {
        isPumping = true;
        UpdateVisualFeedback(true);
        
        if (pumpLegs != null && pumpLegs.Length > 0 && pumpLegs[legIndex] != null && originalLegPositions != null)
        {
            Transform leg = pumpLegs[legIndex];
            Vector3 originalPos = originalLegPositions[legIndex];
            Vector3 pressedPos = originalPos + Vector3.down * legPressDistance;
            
            float elapsed = 0f;
            while (elapsed < pumpSpeed / 2)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / (pumpSpeed / 2);
                leg.localPosition = Vector3.Lerp(originalPos, pressedPos, t);
                yield return null;
            }
            
            IncreasePressure();
            
            if (pumpSound != null)
                audioSource.PlayOneShot(pumpSound, pumpSoundVolume);
            
            elapsed = 0f;
            while (elapsed < pumpSpeed / 2)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / (pumpSpeed / 2);
                leg.localPosition = Vector3.Lerp(pressedPos, originalPos, t);
                yield return null;
            }
            
            leg.localPosition = originalPos;
        }
        else
        {
            IncreasePressure();
            if (pumpSound != null)
                audioSource.PlayOneShot(pumpSound, pumpSoundVolume);
            yield return new WaitForSeconds(0.2f);
        }
        
        isPumping = false;
        UpdateVisualFeedback(false);
        pumpCoroutine = null;
    }
    
    private void IncreasePressure()
    {
        Debug.Log("=== IncreasePressure CALLED ===");
        
        if (pressureController == null)
        {
            Debug.LogError("PressureController не найден!");
            return;
        }
        
        pressureController.IncreasePressureOnce();
        Debug.Log("PressureController.IncreasePressureOnce() вызван");
    }
    
    private void ShowLegHint()
    {
        Debug.Log($"Выбрана ножка {currentLegIndex + 1} из {pumpLegs.Length}");
        
        if (pumpLegs == null) return;
        
        for (int i = 0; i < pumpLegs.Length; i++)
        {
            if (pumpLegs[i] != null)
            {
                Renderer legRenderer = pumpLegs[i].GetComponent<Renderer>();
                if (legRenderer != null)
                {
                    MaterialPropertyBlock legBlock = new MaterialPropertyBlock();
                    legRenderer.GetPropertyBlock(legBlock);
                    legBlock.SetColor("_Color", Color.white);
                    legRenderer.SetPropertyBlock(legBlock);
                }
            }
        }
    }
    
    private void UpdateVisuals()
    {
        if (positionText != null)
        {
            positionText.gameObject.SetActive(isHovered || isInteracting || isSelected);
        }
    }
    
    private void UpdateVisualFeedback(bool isPumpingNow = false)
    {
        if (pumpRenderer == null || _pumpPropBlock == null) return;
        
        Color targetColor = _pumpDefaultColor;
        if (isPumpingNow)
            targetColor = pumpingColor;
        else if (isInteracting)
            targetColor = activeColor;
        else if (isSelected)
            targetColor = Color.cyan;
        else if (isHovered)
            targetColor = hoverColor;
        
        _pumpPropBlock.SetColor("_Color", targetColor);
        pumpRenderer.SetPropertyBlock(_pumpPropBlock);
    }
    
    public void Interact(Transform interactor)
    {
        Debug.Log($"Pump Interact вызван, isInteracting={isInteracting}");
        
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
        Debug.Log($"Помпа {gameObject.name}: ВХОД в режим");
        isInteracting = true;
        
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        
        if (positionText != null)
            positionText.gameObject.SetActive(true);
        
        UpdateVisualFeedback(false);
        
        if (interactionSystem != null)
            interactionSystem.StartCurrentAction(this);
        
        Debug.Log($"Режим помпы: нажмите {pumpKey} для качания");
    }
    
    private void ExitInteractionMode()
    {
        Debug.Log($"Помпа {gameObject.name}: ВЫХОД из режима");
        isInteracting = false;
        
        if (pumpCoroutine != null)
        {
            StopCoroutine(pumpCoroutine);
            pumpCoroutine = null;
            isPumping = false;
            
            if (pumpLegs != null && originalLegPositions != null)
            {
                for (int i = 0; i < pumpLegs.Length; i++)
                {
                    if (pumpLegs[i] != null)
                        pumpLegs[i].localPosition = originalLegPositions[i];
                }
            }
        }
        
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        if (positionText != null)
            positionText.gameObject.SetActive(isHovered || isSelected);
        
        UpdateVisualFeedback(false);
        
        if (interactionSystem != null)
            interactionSystem.EndCurrentAction();
        
        if (pumpLegs != null)
        {
            for (int i = 0; i < pumpLegs.Length; i++)
            {
                if (pumpLegs[i] != null)
                {
                    Renderer legRenderer = pumpLegs[i].GetComponent<Renderer>();
                    if (legRenderer != null)
                    {
                        MaterialPropertyBlock legBlock = new MaterialPropertyBlock();
                        legRenderer.GetPropertyBlock(legBlock);
                        legBlock.SetColor("_Color", Color.white);
                        legRenderer.SetPropertyBlock(legBlock);
                    }
                }
            }
        }
    }
    
    public void OnHoverEnter()
    {
        if (isInteracting) return;
        isHovered = true;
        UpdateVisualFeedback(false);
        
        if (positionText != null && !isInteracting)
            positionText.gameObject.SetActive(true);
    }
    
    public void OnHoverExit()
    {
        if (isInteracting) return;
        isHovered = false;
        UpdateVisualFeedback(false);
        
        if (positionText != null && !isInteracting && !isSelected)
            positionText.gameObject.SetActive(false);
    }
    
    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateVisualFeedback(false);
    }
    
    public string GetInteractionPrompt()
    {
        return $"{interactionPrompt} ({interactionKey}) - качает давление";
    }
}