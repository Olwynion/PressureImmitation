using UnityEngine;
using UnityEngine.UI;

public class IKSU_UI_Controller : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private IKSU_260 iksuObject;
    
    void Start()
    {
    }
    
    void Update()
    {
        // Закрытие по Escape даже когда курсор на UI
        if (Input.GetKeyDown(KeyCode.H))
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
    
    void OnDestroy()
    {
    }
}