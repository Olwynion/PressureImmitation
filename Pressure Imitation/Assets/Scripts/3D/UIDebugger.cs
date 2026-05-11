using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIDebugger : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private bool showClicks = true;
    [SerializeField] private bool showHovers = false;
    [SerializeField] private Color clickColor = Color.green;
    [SerializeField] private Color hoverColor = Color.yellow;
    
    private GraphicRaycaster graphicRaycaster;
    private EventSystem eventSystem;
    
    void Start()
    {
        // Добавляем Raycaster если нет
        graphicRaycaster = GetComponent<GraphicRaycaster>();
        if (graphicRaycaster == null)
            graphicRaycaster = gameObject.AddComponent<GraphicRaycaster>();
        
        eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject eventSystemGO = new GameObject("EventSystem");
                eventSystem = eventSystemGO.AddComponent<EventSystem>();
                eventSystemGO.AddComponent<StandaloneInputModule>();
            }
        }
    }
    
    void Update()
    {
        // Отслеживаем нажатие ЛКМ
        if (Input.GetMouseButtonDown(0) && showClicks)
        {
            DetectUIClick();
        }
        
        // Отслеживаем наведение
        if (showHovers)
        {
            DetectUIHover();
        }
    }
    
    private void DetectUIClick()
    {
        PointerEventData pointerData = new PointerEventData(eventSystem);
        pointerData.position = Input.mousePosition;
        
        System.Collections.Generic.List<RaycastResult> results = new System.Collections.Generic.List<RaycastResult>();
        graphicRaycaster.Raycast(pointerData, results);
        
        if (results.Count > 0)
        {
            GameObject clickedObject = results[0].gameObject;
            string objectName = GetUIName(clickedObject);
            
            Debug.Log($"<color=#{ColorUtility.ToHtmlStringRGB(clickColor)}>🔘 КЛИК ПО UI: {objectName}</color>");
            
            // Дополнительная информация
            Button button = clickedObject.GetComponent<Button>();
            if (button != null)
            {
                Debug.Log($"   └─ Это кнопка! Текст: {GetButtonText(button)}");
            }
            
            Toggle toggle = clickedObject.GetComponent<Toggle>();
            if (toggle != null)
            {
                Debug.Log($"   └─ Это переключатель! Состояние: {toggle.isOn}");
            }
            
            Slider slider = clickedObject.GetComponent<Slider>();
            if (slider != null)
            {
                Debug.Log($"   └─ Это слайдер! Значение: {slider.value}");
            }
            
            InputField inputField = clickedObject.GetComponent<InputField>();
            if (inputField != null)
            {
                Debug.Log($"   └─ Это поле ввода!");
            }
        }
        else
        {
            Debug.Log($"<color=red>❌ Клик НЕ по UI (по 3D объекту или пустоте)</color>");
        }
    }
    
    private void DetectUIHover()
    {
        PointerEventData pointerData = new PointerEventData(eventSystem);
        pointerData.position = Input.mousePosition;
        
        System.Collections.Generic.List<RaycastResult> results = new System.Collections.Generic.List<RaycastResult>();
        graphicRaycaster.Raycast(pointerData, results);
        
        if (results.Count > 0)
        {
            GameObject hoverObject = results[0].gameObject;
            Debug.Log($"<color=#{ColorUtility.ToHtmlStringRGB(hoverColor)}>👉 НАВЕДЕНИЕ: {GetUIName(hoverObject)}</color>");
        }
    }
    
    private string GetUIName(GameObject obj)
    {
        // Пытаемся найти текст на кнопке
        Text text = obj.GetComponentInChildren<Text>();
        if (text != null && !string.IsNullOrEmpty(text.text))
            return $"{obj.name} (\"{text.text}\")";
        
        // Пытаемся найти TextMeshPro
        TMPro.TextMeshProUGUI tmpText = obj.GetComponentInChildren<TMPro.TextMeshProUGUI>();
        if (tmpText != null && !string.IsNullOrEmpty(tmpText.text))
            return $"{obj.name} (\"{tmpText.text}\")";
        
        return obj.name;
    }
    
    private string GetButtonText(Button button)
    {
        Text text = button.GetComponentInChildren<Text>();
        if (text != null) return text.text;
        
        TMPro.TextMeshProUGUI tmpText = button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
        if (tmpText != null) return tmpText.text;
        
        return "Нет текста";
    }
}