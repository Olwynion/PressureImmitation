using UnityEngine;
using System.Collections.Generic;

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
    private List<IInteractable> _activeStack = new List<IInteractable>();
    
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
            IInteractable top = GetActiveInteractable();
            
            if (top != null)
            {
                if (currentInteractable != null)
                {
                    if (currentInteractable == top)
                    {
                        top.StopInteraction();
                        EndCurrentAction();
                    }
                    else if (!top.BlocksOtherInteraction())
                    {
                        currentInteractable.Interact(playerTransform);
                        StartCurrentAction(currentInteractable);
                    }
                    else
                    {
                        Debug.Log("[InteractionSystem] Активный объект блокирует другие взаимодействия!");
                    }
                }
            }
            else if (currentInteractable != null)
            {
                currentInteractable.Interact(playerTransform);
                StartCurrentAction(currentInteractable);
            }
        }
    }
    
    public void StartCurrentAction(IInteractable interactable)
    {
        if (!_activeStack.Contains(interactable))
        {
            _activeStack.Add(interactable);
        }
        HideInteractionPrompt();
        Debug.Log($"[InteractionSystem] START: {interactable}, стэк={_activeStack.Count}");
    }
    
    public void EndCurrentAction()
    {
        if (_activeStack.Count > 0)
        {
            _activeStack.RemoveAt(_activeStack.Count - 1);
        }
        
        TryShowPrompt();
        Debug.Log($"[InteractionSystem] END: стэк={_activeStack.Count}");
    }
    
    public void EndAction(IInteractable interactable)
    {
        _activeStack.Remove(interactable);
        TryShowPrompt();
        Debug.Log($"[InteractionSystem] END (targeted): {interactable}, стэк={_activeStack.Count}");
    }
    
    private void TryShowPrompt()
    {
        if (currentInteractable != null && !IsActionActive())
            ShowInteractionPrompt(currentInteractable.GetInteractionPrompt(), currentInteractable.GetInteractionKey());
        else if (currentInteractable == null)
            HideInteractionPrompt();
    }
    
    public bool IsActionActive()
    {
        return _activeStack.Count > 0;
    }
    
    public IInteractable GetActiveInteractable()
    {
        return _activeStack.Count > 0 ? _activeStack[_activeStack.Count - 1] : null;
    }
    
    public bool IsMovementBlocked()
    {
        for (int i = 0; i < _activeStack.Count; i++)
        {
            if (_activeStack[i] != null && _activeStack[i].BlocksOtherInteraction())
                return true;
        }
        return false;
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
                if (IsMovementBlocked() && interactable != GetActiveInteractable())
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
                    
                    if (!IsActionActive())
                        ShowInteractionPrompt(currentInteractable.GetInteractionPrompt(), currentInteractable.GetInteractionKey());
                }
                return;
            }
        }
        
        if (currentInteractable != null)
        {
            currentInteractable.OnHoverExit();
            currentInteractable = null;
            
            if (!IsActionActive())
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
