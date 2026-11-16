using UnityEngine;
using System.Collections.Generic;

public class InteractionSystem : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private float interactionRange = 3f;
    [SerializeField] private LayerMask interactableLayer = -1;
    
    [SerializeField] private ThreeD.InteractionHintPanel hintPanel;
    [Header("UI Settings")]
    [SerializeField] private GameObject interactionPromptUI;
    [SerializeField] private TMPro.TextMeshProUGUI promptText;
    [SerializeField] private float fadeSpeed = 5f;
    [SerializeField] private float backgroundOpacity = 0.6f;
    
    [Header("References")]
    [SerializeField] private Camera playerCam;
    [SerializeField] private Transform playerTransform;
    
    private float _refreshTimer;
    private IInteractable currentInteractable;
    private List<IInteractable> _activeStack = new List<IInteractable>();
    private CanvasGroup _promptCanvasGroup;
    private float _promptTargetAlpha;
    private UnityEngine.UI.Image _promptBackground;
    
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

        if (interactionPromptUI != null)
        {
            interactionPromptUI.SetActive(true);
            _promptCanvasGroup = interactionPromptUI.GetComponent<CanvasGroup>();
            if (_promptCanvasGroup == null)
                _promptCanvasGroup = interactionPromptUI.AddComponent<CanvasGroup>();
            _promptCanvasGroup.alpha = 0f;
            _promptTargetAlpha = 0f;
        if (hintPanel != null) hintPanel.SetPrimary("");

            var bgTransform = interactionPromptUI.transform.Find("Background");
            if (bgTransform != null)
                _promptBackground = bgTransform.GetComponent<UnityEngine.UI.Image>();
        }
    }
    
    void Update()
    {
        HandleInteractionRaycast();
        _refreshTimer -= Time.deltaTime;
        if (_refreshTimer <= 0f) { RefreshPrompt(); _refreshTimer = 0.1f; }
        HandlePromptFade();

        KeyCode currentKey = SettingsManager.interactKey;
        if (currentInteractable != null)
        {
            currentKey = currentInteractable.GetInteractionKey();
        }
        
        if (Input.GetKeyDown(currentKey))
        {
            IInteractable top = GetActiveInteractable();
            
            if (top != null)
            {
                if (currentInteractable == top || Input.GetKeyDown(top.GetInteractionKey()))
                {
                    top.StopInteraction();
                    EndAction(top);
                }
                else if (currentInteractable != null && !top.BlocksOtherInteraction())
                {
                    currentInteractable.Interact(playerTransform);
                    StartCurrentAction(currentInteractable);
                }
                else if (currentInteractable != null)
                {
                    Debug.Log("[InteractionSystem] Активный объект блокирует другие взаимодействия!");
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
        // Мгновенное действие с разъёмом не должно блокировать движение и следующие действия.
        if (interactable == null || !interactable.IsActive) return;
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
            if (hit.collider.TryGetComponent<ValveController>(out var branchValve) && branchValve.IsLaboratoryBranch)
                interactable = branchValve;
            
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
    
    private void HandlePromptFade()
    {
        if (hintPanel != null || _promptCanvasGroup == null) return;

        _promptCanvasGroup.alpha = Mathf.Lerp(
            _promptCanvasGroup.alpha, _promptTargetAlpha,
            Time.deltaTime * fadeSpeed);

        if (_promptBackground != null)
        {
            var c = _promptBackground.color;
            c.a = backgroundOpacity * _promptCanvasGroup.alpha;
            _promptBackground.color = c;
        }
    }

    private void RefreshPrompt()
    {
        if (currentInteractable != null && promptText != null)
        {
            string key = currentInteractable.GetInteractionKey().ToString();
            if (hintPanel != null)
            {
                if (_promptTargetAlpha > 0f && !IsActionActive()) hintPanel.SetPrimary(FormatPrompt(currentInteractable.GetInteractionPrompt(), currentInteractable.GetInteractionKey()));
            }
            else promptText.text = FormatPrompt(currentInteractable.GetInteractionPrompt(), currentInteractable.GetInteractionKey());
        }
    }

    private void ShowInteractionPrompt(string prompt, KeyCode key)
    {
        if (interactionPromptUI == null) return;
        if (hintPanel != null) hintPanel.SetPrimary(FormatPrompt(prompt, key));
        else if (promptText != null) promptText.text = FormatPrompt(prompt, key);
        _promptTargetAlpha = 1f;
    }
    public void SetPromptText(string text, KeyCode key)
    {
        if (interactionPromptUI != null && promptText != null)
        {
            if (hintPanel != null) hintPanel.SetPrimary(FormatPrompt(text, key));
            else promptText.text = FormatPrompt(text, key);
            _promptTargetAlpha = 1f;
        }
    }

    public bool SetInspectionHint(string text, bool exclusive)
    {
        if (hintPanel == null) return false;
        hintPanel.SetInspection(text, exclusive);
        return true;
    }

    private static string FormatPrompt(string prompt, KeyCode key)
    {
        // Клавиша показывается один раз, перед коротким описанием действия.
        return $"[{key}] {prompt.Replace($" ({key})", string.Empty)}";
    }

    private void HideInteractionPrompt()
    {
        _promptTargetAlpha = 0f;
        if (hintPanel != null) hintPanel.SetPrimary("");
    }
}


