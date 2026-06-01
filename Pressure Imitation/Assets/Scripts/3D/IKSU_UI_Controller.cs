using UnityEngine;

public class IKSU_UI_Controller : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private IKSU_260 iksuObject;
    
    void Update()
    {
        KeyCode closeKey = (iksuObject != null) ? iksuObject.GetInteractionKey() : KeyCode.None;
        if (Input.GetKeyDown(closeKey) || Input.GetKeyDown(KeyCode.Escape))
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
