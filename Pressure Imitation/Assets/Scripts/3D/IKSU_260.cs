using UnityEngine;

public class IKSU_260 : MonoBehaviour, IInteractable
{
    [Header("IKSU-260 Settings")]
    [SerializeField] private GameObject iksuUI;
    [SerializeField] private GameObject iksuMesh;
    [SerializeField] private string interactionPrompt = "использовать ИКСУ-260";
    
    private bool isActive = false;
    private InteractionSystem interactionSystem;
    
    void Start()
    {
        interactionSystem = FindObjectOfType<InteractionSystem>();
    }
    
    public void Interact(Transform interactor)
    {
        if (!isActive)
            ActivateIKSU();
        else
            DeactivateIKSU();
    }
    
    public void StopInteraction()
    {
        if (isActive)
            DeactivateIKSU();
    }
    
    private void ActivateIKSU()
    {
        isActive = true;
        
        if (iksuUI != null)
            iksuUI.SetActive(true);
        if (iksuMesh != null)
            iksuMesh.SetActive(false);
        
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        
        if (interactionSystem != null)
            interactionSystem.StartCurrentAction(this);
    }
    
    private void DeactivateIKSU()
    {
        isActive = false;
        
        if (iksuUI != null)
            iksuUI.SetActive(false);
        if (iksuMesh != null)
            iksuMesh.SetActive(true);
        
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        if (interactionSystem != null)
            interactionSystem.EndCurrentAction();
    }
    
    public void OnHoverEnter() { }
    public void OnHoverExit() { }
    
    public string GetInteractionPrompt() => interactionPrompt;
}