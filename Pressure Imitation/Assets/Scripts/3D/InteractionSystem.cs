using UnityEngine;

public class InteractionSystem : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private float interactionRange = 3f;
    [SerializeField] private KeyCode interactionKey = KeyCode.E;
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
    }
    
    void Update()
    {
        HandleInteractionRaycast();
        
        if (Input.GetKeyDown(interactionKey))
        {
            Debug.Log($"InteractionSystem: Нажата E, isActionActive={isActionActive}");
            
            if (isActionActive && activeInteractable != null)
            {
                Debug.Log("InteractionSystem: Вызываем StopInteraction");
                activeInteractable.StopInteraction();
            }
            else if (currentInteractable != null)
            {
                Debug.Log("InteractionSystem: Вызываем Interact");
                currentInteractable.Interact(playerTransform);
            }
        }
    }
    
    public void StartCurrentAction(IInteractable interactable)
    {
        isActionActive = true;
        activeInteractable = interactable;
        HideInteractionPrompt();
        Debug.Log($"InteractionSystem: Action active = true");
    }
    
    public void EndCurrentAction()
    {
        isActionActive = false;
        activeInteractable = null;
        
        if (currentInteractable != null)
            ShowInteractionPrompt(currentInteractable.GetInteractionPrompt());
        
        Debug.Log($"InteractionSystem: Action active = false");
    }
    
    public bool IsActionActive()
    {
        return isActionActive;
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
                if (currentInteractable != interactable)
                {
                    if (currentInteractable != null)
                        currentInteractable.OnHoverExit();
                    
                    currentInteractable = interactable;
                    currentInteractable.OnHoverEnter();
                    
                    if (!isActionActive)
                        ShowInteractionPrompt(currentInteractable.GetInteractionPrompt());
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
    
    private void ShowInteractionPrompt(string prompt)
    {
        if (interactionPromptUI != null)
        {
            interactionPromptUI.SetActive(true);
            if (promptText != null)
                promptText.text = $"Нажмите {interactionKey} чтобы {prompt}";
        }
    }
    
    private void HideInteractionPrompt()
    {
        if (interactionPromptUI != null)
            interactionPromptUI.SetActive(false);
    }
}