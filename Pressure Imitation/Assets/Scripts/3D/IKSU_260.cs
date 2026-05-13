using UnityEngine;

public class IKSU_260 : MonoBehaviour, IInteractable
{
    [Header("IKSU-260 Settings")]
    [SerializeField] private GameObject iksuUI;
    [SerializeField] private GameObject iksuMesh;
    [SerializeField] private string interactionPrompt = "взять ИКСУ-260";
    [SerializeField] private KeyCode interactionKey = KeyCode.N;
    
    [Header("Interaction Behavior")]
    [SerializeField] private bool blocksOtherInteraction = false; // НЕ блокирует
    
    private bool isActive = false;
    private InteractionSystem interactionSystem;
    
    public bool IsActive => isActive;
    
    void Start()
    {
        interactionSystem = FindObjectOfType<InteractionSystem>();
        
        if (iksuUI != null)
            iksuUI.SetActive(false);
        
        Collider col = GetComponent<Collider>();
        if (col == null)
        {
            Debug.LogWarning($"На объекте {gameObject.name} НЕТ КОЛЛАЙДЕРА!");
        }
    }
    
    public void Interact(Transform interactor)
    {
        Debug.Log($"IKSU-260: Interact вызван, isActive={isActive}");
        
        if (!isActive)
        {
            ActivateIKSU();
        }
        else
        {
            DeactivateIKSU();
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
        
        Debug.Log($"ИКСУ-260 взят. Блокировка других: {(blocksOtherInteraction ? "ВКЛ" : "ВЫКЛ")}");
    }
    
    private void DeactivateIKSU()
    {
        Debug.Log("IKSU-260: Деактивация (убираем)");
        isActive = false;
        
        if (iksuUI != null)
            iksuUI.SetActive(false);
        
        if (iksuMesh != null)
            iksuMesh.SetActive(true);
        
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
            return $"убрать ИКСУ-260 ({interactionKey})";
        return $"{interactionPrompt} ({interactionKey})";
    }
    
    void Update()
    {
        if (isActive && Input.GetKeyDown(KeyCode.Escape))
        {
            DeactivateIKSU();
        }
    }
}