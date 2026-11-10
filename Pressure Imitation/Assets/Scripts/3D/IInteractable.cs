using UnityEngine;

public interface IInteractable
{
    void Interact(Transform interactor);
    void StopInteraction();
    string GetInteractionPrompt();
    void OnHoverEnter();
    void OnHoverExit();
    KeyCode GetInteractionKey();
    bool BlocksOtherInteraction();
    bool IsActive { get; } // Добавляем свойство для проверки активности
}

