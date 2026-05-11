using UnityEngine;

public class ValveManager : MonoBehaviour
{
    [Header("Valve Management")]
    [SerializeField] private ValveController[] allValves;
    
    private ValveController currentlySelectedValve = null;

    private void Start()
    {
        if (allValves == null || allValves.Length == 0)
        {
            allValves = FindObjectsOfType<ValveController>();
        }
        
        DeselectAllValves();
        Debug.Log($"ValveManager initialized. Found {allValves.Length} valves.");
    }

    private void Update()
    {
        // Отмена выбора по Escape
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            DeselectAllValves();
        }
    }

    public void SelectValve(ValveController valveToSelect)
    {
        // Если кликаем по уже выбранному клапану - снимаем выбор
        if (currentlySelectedValve == valveToSelect)
        {
            DeselectAllValves();
            return;
        }

        // Сначала снимаем выбор со всех клапанов
        DeselectAllValves();
        
        // Выбираем новый клапан
        currentlySelectedValve = valveToSelect;
        valveToSelect.SetSelected(true);
        
        Debug.Log($"Selected valve: {valveToSelect.gameObject.name}");
    }

    public void DeselectAllValves()
    {
        foreach (ValveController valve in allValves)
        {
            if (valve != null)
            {
                valve.SetSelected(false);
            }
        }
        
        currentlySelectedValve = null;
        Debug.Log("Deselected all valves");
    }
}