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
    private readonly RaycastHit[] _pickHits = new RaycastHit[64];
    private ThreeD.PumpReliefControl _pumpRelief;
    private Laboratory.LabConnectionPorts _connectionPorts;
    private Ray _aimRay;
    public void RegisterConnectionPorts(Laboratory.LabConnectionPorts ports) => _connectionPorts = ports;
    public bool TryCancelConnectionSelection() => _connectionPorts != null &&
        (_connectionPorts.LastCancelFrame == Time.frameCount || _connectionPorts.CancelSelection());
    public void RegisterPumpRelief(ThreeD.PumpReliefControl control) => _pumpRelief = control;
    public int LastReliefExitFrame { get; private set; } = -1;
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
        if (hintPanel != null)
        {
            string connection = "";
            if (_connectionPorts != null && _connectionPorts.MarkersVisible)
            {
                if (currentInteractable is Laboratory.LabConnectionPort port)
                    connection = FormatPrompt(port.GetInteractionPrompt(), port.GetInteractionKey());
                else
                {
                    var distant = playerCam != null ? _connectionPorts.ResolvePort(_aimRay, 35f) : null;
                    if (distant != null && Vector3.Distance(_aimRay.origin, distant.transform.position) > Laboratory.LabConnectionPorts.InteractionDistance)
                        connection = "Подойдите ближе: " + distant.Title;
                    else if (_connectionPorts.Pending != null) connection = _connectionPorts.Status;
                }
            }
            hintPanel.SetConnection(connection);
        }

        KeyCode currentKey = SettingsManager.interactKey;
        if (currentInteractable != null)
        {
            currentKey = currentInteractable.GetInteractionKey();
        }
        
        if (Input.GetKeyDown(currentKey))
            ActivateTarget(currentInteractable, currentKey);
    }

    public void ActivateTarget(IInteractable target, KeyCode key)
    {
        {
            IInteractable top = GetActiveInteractable();
            
            if (top != null)
            {
                if (target != null && target != top && (!top.BlocksOtherInteraction() || IsOwnedPumpControl(target, top)))
                {
                    target.Interact(playerTransform);
                    StartCurrentAction(target);
                }
                else if (target == top || key == top.GetInteractionKey())
                {
                    top.StopInteraction();
                    EndAction(top);
                }
                else if (target != null)
                {
                    Debug.Log("[InteractionSystem] Активный объект блокирует другие взаимодействия!");
                }
            }
            else if (target != null)
            {
                target.Interact(playerTransform);
                StartCurrentAction(target);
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
        if (interactable is ThreeD.PumpReliefControl) LastReliefExitFrame = Time.frameCount;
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
        
        Ray ray = Cursor.lockState == CursorLockMode.Locked
            ? playerCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0))
            : playerCam.ScreenPointToRay(Input.mousePosition);
        _aimRay = ray;
        IInteractable target = ResolveInteractionTarget(ray);
        if (target != null)
        {
            IInteractable interactable = target;
            
            if (interactable != null)
            {
                if (IsMovementBlocked() && interactable != GetActiveInteractable() && !IsOwnedPumpControl(interactable, GetActiveInteractable()))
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

    public IInteractable ResolveInteractionTarget(Ray ray)
    {
        float range = Mathf.Max(interactionRange, _connectionPorts != null ? Laboratory.LabConnectionPorts.InteractionDistance : 5.5f);
        if (_pumpRelief != null && _pumpRelief.Pump.IsActive)
            range = Mathf.Max(range, Vector3.Distance(ray.origin, _pumpRelief.transform.position) + 0.5f);
        int count = Physics.RaycastNonAlloc(ray, _pickHits, range, interactableLayer, QueryTriggerInteraction.Ignore);
        int nearest = -1, relief = -1;
        for (int i = 0; i < count; i++)
        {
            if (nearest < 0 || _pickHits[i].distance < _pickHits[nearest].distance) nearest = i;
            if (_pickHits[i].collider.TryGetComponent<ThreeD.PumpReliefControl>(out _)) relief = i;
        }
        if (nearest < 0) return _connectionPorts != null ? _connectionPorts.ResolvePort(ray, range) : null;
        if (relief >= 0)
        {
            var control = _pickHits[relief].collider.GetComponent<ThreeD.PumpReliefControl>();
            // Пропускаем лишь общий коллайдер этой же помпы; посторонние предметы перекрывают клапан.
            if (nearest == relief || _pickHits[nearest].collider.transform == control.Pump.transform)
            {
                var socket = _connectionPorts != null ? _connectionPorts.ResolvePort(ray, range) : null;
                if (socket != null && socket.transform.GetComponentInParent<PumpController>() == control.Pump &&
                    AimOffset(ray, socket.transform.position) < AimOffset(ray, control.transform.position))
                    return socket;
                return control;
            }
        }
        var collider = _pickHits[nearest].collider;
        if (_pickHits[nearest].distance <= interactionRange && collider.TryGetComponent<ValveController>(out var valve) && valve.IsLaboratoryBranch)
            return valve;
        var port = _connectionPorts != null ? _connectionPorts.ResolvePort(ray, range) : null;
        if (port != null) return port;
        if (_pickHits[nearest].distance > interactionRange) return null;
        if (collider.GetComponent<Laboratory.LabConnectionPort>() != null) return null;
        return collider.GetComponent<IInteractable>();
    }

    private static float AimOffset(Ray ray, Vector3 point)
    {
        var delta = point - ray.origin;
        return Vector3.Cross(delta, ray.direction.normalized).magnitude / Mathf.Max(.001f, Vector3.Dot(delta, ray.direction.normalized));
    }

    private static bool IsOwnedPumpControl(IInteractable target, IInteractable active)
    {
        return target is ThreeD.PumpReliefControl control && control.Pump == active;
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


