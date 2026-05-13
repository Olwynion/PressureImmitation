using UnityEngine;

public class IKSU_260 : MonoBehaviour, IInteractable
{
    [Header("IKSU-260 Settings")]
    [SerializeField] private GameObject iksuUI;
    [SerializeField] private GameObject iksuMesh;
    [SerializeField] private string interactionPrompt = "взять ИКСУ-260";
    [SerializeField] private KeyCode interactionKey = KeyCode.N;
    [SerializeField] private KeyCode closeKey = KeyCode.Escape;
    
    [Header("Interaction Behavior")]
    [SerializeField] private bool blocksOtherInteraction = false;
    
    private bool isActive = false;
    private InteractionSystem interactionSystem;
    private PlayerController playerController;
    
    public bool IsActive => isActive;
    
    void Start()
    {
        interactionSystem = FindObjectOfType<InteractionSystem>();
        playerController = FindObjectOfType<PlayerController>();
        
        if (iksuUI != null)
            iksuUI.SetActive(false);
        
        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            Debug.LogWarning($"На объекте {gameObject.name} НЕТ КОЛЛАЙДЕРА!");
        }
    }
    
    void Update()
    {
        // Обработка закрытия ИКСУ по клавише Escape
        if (isActive && Input.GetKeyDown(closeKey))
        {
            DeactivateIKSU();
        }
    }
    
    public void Interact(Transform interactor)
    {
        Debug.Log($"IKSU-260: Interact вызван, isActive={isActive}");
        
        if (!isActive)
        {
            ActivateIKSU();
        }
    }
    
    public void StopInteraction()
    {
        if (isActive)
            DeactivateIKSU();
    }
    
    public KeyCode GetInteractionKey()
    {
        return interactionKey;
    }
    
    public bool BlocksOtherInteraction()
    {
        return blocksOtherInteraction;
    }
    
    private void ActivateIKSU()
    {
        Debug.Log("IKSU-260: Активация (берём в руки)");
        isActive = true;
        
        if (iksuUI != null)
            iksuUI.SetActive(true);
        
        if (iksuMesh != null)
            iksuMesh.SetActive(false);
        
        if (interactionSystem != null)
            interactionSystem.StartCurrentAction(this);
        
        // Принудительно разблокируем курсор через PlayerController
        if (playerController != null)
        {
            playerController.ForceCursorLock(false); // false = разблокирован
        }
        else
        {
            // Fallback если PlayerController не найден
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        
        Debug.Log($"ИКСУ-260 взят. Для закрытия нажмите {closeKey}");
    }
    
    private void DeactivateIKSU()
    {
        Debug.Log("IKSU-260: Деактивация (убираем)");
        isActive = false;
        
        if (iksuUI != null)
            iksuUI.SetActive(false);
        
        if (iksuMesh != null)
            iksuMesh.SetActive(true);
        
        // Возвращаем курсор в игровой режим
        if (playerController != null)
        {
            // Блокируем курсор обратно только если он должен быть заблокирован по умолчанию
            playerController.ForceCursorLock(true);
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        
        if (interactionSystem != null && interactionSystem.IsActionActive())
        {
            interactionSystem.EndCurrentAction();
        }
        
        Debug.Log("ИКСУ-260 убран");
    }
    
    public void OnHoverEnter() { }
    public void OnHoverExit() { }
    
    public string GetInteractionPrompt()
    {
        if (isActive)
            return $"убрать ИКСУ-260 ({closeKey})";
        return $"{interactionPrompt} ({interactionKey})";
    }
}