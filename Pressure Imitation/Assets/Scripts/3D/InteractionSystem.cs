using UnityEngine;

public class InteractionSystem : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private float interactionRange = 3f;
    [SerializeField] private KeyCode defaultInteractionKey = KeyCode.E;
    [SerializeField] private LayerMask interactableLayer = -1;
    
    [Header("UI Settings")]
    [SerializeField] private GameObject interactionPromptUI;
    [SerializeField] private TMPro.TextMeshProUGUI promptText;
    
    [Header("References")]
    [SerializeField] private Camera playerCam;
    [SerializeField] private Transform playerTransform;
    
    private IInteractable currentInteractable;
    private IInteractable activeInteractable;
    private bool isActionActive = false;
    
    void Start()
    {
        if (playerCam == null)
        {
            playerCam = GetComponentInChildren<Camera>();
            if (playerCam == null)
                playerCam = Camera.main;
        }
        
        if (playerTransform == null)
            playerTransform = transform;
        
        if (interactionPromptUI != null)
            interactionPromptUI.SetActive(false);
        
        if (interactableLayer.value == 0 || interactableLayer.value == 256)
            interactableLayer = ~0;
        
        Debug.Log("[InteractionSystem] Система инициализирована");
    }
    
    void Update()
    {
        HandleInteractionRaycast();
        
        KeyCode currentKey = defaultInteractionKey;
        if (currentInteractable != null)
        {
            currentKey = currentInteractable.GetInteractionKey();
        }
        
        if (Input.GetKeyDown(currentKey))
        {
            Debug.Log($"[InteractionSystem] Нажата клавиша {currentKey}, isActionActive={isActionActive}, activeInteractable={activeInteractable}");
            
            // Случай 1: Активен ИКСУ (НЕ блокирует)
            if (isActionActive && activeInteractable is IKSU_260)
            {
                // Если нажата клавиша ДРУГОГО объекта - начинаем взаимодействие с ним, ИКСУ остаётся
                if (currentInteractable != null && currentInteractable != activeInteractable)
                {
                    Debug.Log($"[InteractionSystem] ИКСУ активен, начинаем взаимодействие с {currentInteractable}");
                    currentInteractable.Interact(playerTransform);
                    // НЕ завершаем ИКСУ, просто добавляем новое действие
                    StartCurrentAction(currentInteractable);
                    return;
                }
                
                // Если нажата клавиша ИКСУ - убираем ИКСУ
                if (currentInteractable == activeInteractable)
                {
                    Debug.Log("[InteractionSystem] Убираем ИКСУ");
                    activeInteractable.StopInteraction();
                    EndCurrentAction();
                }
                return;
            }
            
            // Случай 2: Активен другой объект (вентиль/помпа - БЛОКИРУЕТ)
            if (isActionActive && activeInteractable != null && activeInteractable.BlocksOtherInteraction())
            {
                // Если нажата клавиша ИКСУ - закрываем текущий объект, но ИКСУ остаётся
                if (currentInteractable is IKSU_260)
                {
                    Debug.Log("[InteractionSystem] Завершаем текущее действие, ИКСУ остаётся");
                    activeInteractable.StopInteraction();
                    EndCurrentAction();
                    
                    // Активируем ИКСУ
                    currentInteractable.Interact(playerTransform);
                    StartCurrentAction(currentInteractable);
                    return;
                }
                
                // Если нажата клавиша текущего объекта - завершаем его
                if (currentInteractable == activeInteractable)
                {
                    Debug.Log("[InteractionSystem] Завершаем текущее действие");
                    activeInteractable.StopInteraction();
                    EndCurrentAction();
                }
                else
                {
                    Debug.Log("[InteractionSystem] Активный объект блокирует другие взаимодействия!");
                }
                return;
            }
            
            // Случай 3: Нет активного действия - начинаем новое
            if (currentInteractable != null)
            {
                Debug.Log("[InteractionSystem] Начинаем новое взаимодействие");
                currentInteractable.Interact(playerTransform);
                StartCurrentAction(currentInteractable);
            }
        }
    }
    
    public void StartCurrentAction(IInteractable interactable)
    {
        isActionActive = true;
        activeInteractable = interactable;
        HideInteractionPrompt();
        Debug.Log($"[InteractionSystem] START: {interactable}, BlocksOtherInteraction={interactable.BlocksOtherInteraction()}");
    }
    
    public void EndCurrentAction()
    {
        isActionActive = false;
        activeInteractable = null;
        
        if (currentInteractable != null)
            ShowInteractionPrompt(currentInteractable.GetInteractionPrompt(), currentInteractable.GetInteractionKey());
        
        Debug.Log("[InteractionSystem] END: действие завершено");
    }
    
    public bool IsActionActive()
    {
        return isActionActive;
    }
    
    public IInteractable GetActiveInteractable()
    {
        return activeInteractable;
    }
    
    public bool IsMovementBlocked()
    {
        // Движение блокируется только если активен объект, который БЛОКИРУЕТ (вентиль/помпа)
        return isActionActive && activeInteractable != null && activeInteractable.BlocksOtherInteraction();
    }
    
    private void HandleInteractionRaycast()
    {
        if (playerCam == null) return;
        
        Ray ray = playerCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;
        
        if (Physics.Raycast(ray, out hit, interactionRange, interactableLayer))
        {
            IInteractable interactable = hit.collider.GetComponent<IInteractable>();
            
            if (interactable != null)
            {
                // Если активен блокирующий объект и это не тот же объект - не показываем подсказку
                if (IsMovementBlocked() && interactable != activeInteractable)
                {
                    if (currentInteractable != null)
                    {
                        currentInteractable.OnHoverExit();
                        currentInteractable = null;
                    }
                    HideInteractionPrompt();
                    return;
                }
                
                if (currentInteractable != interactable)
                {
                    if (currentInteractable != null)
                        currentInteractable.OnHoverExit();
                    
                    currentInteractable = interactable;
                    currentInteractable.OnHoverEnter();
                    
                    if (!isActionActive)
                        ShowInteractionPrompt(currentInteractable.GetInteractionPrompt(), currentInteractable.GetInteractionKey());
                }
                return;
            }
        }
        
        if (currentInteractable != null)
        {
            currentInteractable.OnHoverExit();
            currentInteractable = null;
            
            if (!isActionActive)
                HideInteractionPrompt();
        }
    }
    
    private void ShowInteractionPrompt(string prompt, KeyCode key)
    {
        if (interactionPromptUI != null)
        {
            interactionPromptUI.SetActive(true);
            if (promptText != null)
                promptText.text = $"Нажмите {key} чтобы {prompt}";
        }
    }
    
    private void HideInteractionPrompt()
    {
        if (interactionPromptUI != null)
            interactionPromptUI.SetActive(false);
    }
}