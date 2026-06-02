using UnityEngine;

public class IKSU_UI_Controller : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private IKSU_260 iksuObject;
    
    void Update()
    {
        // Закрываем ИКСУ только по клавише G (SettingsManager.iksuKey)
        // Escape обрабатывается PauseMenu
        if (Input.GetKeyDown(SettingsManager.iksuKey))
        {
            CloseIKSU();
        }
    }
    
    private void CloseIKSU()
    {
        if (iksuObject == null)
        {
            iksuObject = FindObjectOfType<IKSU_260>();
        }
        
        if (iksuObject != null && iksuObject.IsActive)
        {
            iksuObject.StopInteraction();
        }
    }
}
