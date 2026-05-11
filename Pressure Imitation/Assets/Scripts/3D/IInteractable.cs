using UnityEngine;

public interface IInteractable
{
    void Interact(Transform interactor);
    void StopInteraction();
    string GetInteractionPrompt();
    void OnHoverEnter();
    void OnHoverExit();
}