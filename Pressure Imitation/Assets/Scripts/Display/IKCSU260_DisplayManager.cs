using System.Text;
using UnityEngine;
using TMPro;

public class IKCSU260_DisplayManager : MonoBehaviour
{
    [Header("Элементы интерфейса")]
    [SerializeField] private TextMeshProUGUI displayText;
    [SerializeField] private TextMeshProUGUI statusLine;
    [SerializeField] private TextMeshProUGUI batteryIndicator;
    [SerializeField] private TextMeshProUGUI timeDisplay;
    [SerializeField] private TextMeshProUGUI indicatorText;

    [Header("Настройки дисплея")]
    [SerializeField] private Color textColor = Color.blue;
    [SerializeField] private int menuFontSize = 18;
    [SerializeField] private int measurementFontSize = 32;
    [SerializeField] private int measurementValueFontSize = 40;
    [SerializeField] private int maxLines = 6;
    
    public float currentAlpha = 1.0f; 
    private RectTransform displayRect;
    private bool isMeasurementMode = false;

    public void Initialize()
    {
        if (displayText != null)
        {
            displayRect = displayText.GetComponent<RectTransform>();
            // Убрали принудительный SetupDisplayContainer(), чтобы не ломать верстку из инспектора
        }

        if (statusLine != null)
        {
            statusLine.color = textColor;
            statusLine.fontSize = 12;
            statusLine.alignment = TextAlignmentOptions.BottomLeft;
        }

        if (batteryIndicator != null)
        {
            batteryIndicator.color = textColor;
            batteryIndicator.fontSize = 12;
            batteryIndicator.alignment = TextAlignmentOptions.TopRight;
        }

        if (timeDisplay != null)
        {
            timeDisplay.color = textColor;
            timeDisplay.fontSize = 12;
            timeDisplay.alignment = TextAlignmentOptions.TopLeft;
        }

        if (indicatorText != null)
        {
            // Индикатор настраиваем программно или оставляем как в инспекторе
            // Если он уже настроен в Unity, этот блок можно закомментировать
            var r = indicatorText.rectTransform;
            r.anchorMin = new Vector2(1f, 0f);
            r.anchorMax = new Vector2(1f, 0f);
            r.pivot = new Vector2(1f, 0f);
            r.anchoredPosition = new Vector2(-12f, 8f);
            indicatorText.color = textColor;
            indicatorText.fontSize = 12;
            indicatorText.alignment = TextAlignmentOptions.BottomRight;
        }
    }

    /// <summary>
    /// Применяет настройки для текстового режима.
    /// isMenu = true -> фиксированный шрифт (список пунктов).
    /// isMenu = false -> автосайз (результаты, инструкции).
    /// </summary>
    public void ApplyMenuDisplaySettings(bool isMenu)
    {
        if (displayText == null) return;

        isMeasurementMode = false;
        
        // Применяем цвет с учетом текущего контраста
        Color c = textColor;
        c.a = currentAlpha; 
        displayText.color = c;
        
        displayText.fontStyle = FontStyles.Normal;

        // Выравнивание
        displayText.alignment = TextAlignmentOptions.Top;
        displayText.verticalAlignment = VerticalAlignmentOptions.Middle;
        displayText.horizontalAlignment = HorizontalAlignmentOptions.Center;

        // Отступы
        displayText.margin = new Vector4(8, 12, 8, 12);

        if (isMenu)
        {
            // СПИСОК МЕНЮ: строго фиксированный размер
            displayText.enableWordWrapping = false;
            displayText.overflowMode = TextOverflowModes.Overflow;
            displayText.enableAutoSizing = false; 
            displayText.fontSize = menuFontSize;
        }
        else
        {
            // РЕЗУЛЬТАТЫ / ИНСТРУКЦИИ: автосайз
            displayText.enableWordWrapping = true;
            displayText.overflowMode = TextOverflowModes.Overflow;
            displayText.enableAutoSizing = true;
            displayText.fontSizeMax = menuFontSize;
            displayText.fontSizeMin = 10;
            displayText.fontSize = menuFontSize;
        }
    }

    public void ApplyMeasurementDisplaySettings()
    {
        if (displayText == null) return;

        isMeasurementMode = true;

        // Применяем цвет с учетом текущего контраста
        Color c = textColor;
        c.a = currentAlpha;
        displayText.color = c;

        displayText.fontSize = measurementValueFontSize;
        displayText.fontStyle = FontStyles.Bold;

        displayText.alignment = TextAlignmentOptions.Center;
        displayText.verticalAlignment = VerticalAlignmentOptions.Middle;
        displayText.horizontalAlignment = HorizontalAlignmentOptions.Center;

        displayText.enableWordWrapping = true;
        displayText.overflowMode = TextOverflowModes.Overflow;
        displayText.margin = new Vector4(10, 10, 10, 10);
        displayText.enableAutoSizing = false;
    }

    /// <summary>
    /// Основной метод вывода текста.
    /// Добавлен аргумент isMenu, чтобы различать список и просто текст.
    /// </summary>
    public void DisplayText(string text, bool isMeasurement = false, bool isMenu = false)
    {
        if (displayText == null) return;

        if (isMeasurement)
        {
            ApplyMeasurementDisplaySettings();
            displayText.text = FormatAsMeasurement(text);
        }
        else
        {
            ApplyMenuDisplaySettings(isMenu);
            displayText.text = FormatTextForDisplay(text);
        }

        displayText.ForceMeshUpdate();
    }

    private string FormatAsMeasurement(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        // Если есть переносы, форматируем (первая строка крупно, остальные мелко)
        if (text.Contains("\n"))
        {
            string[] lines = text.Split('\n');
            StringBuilder result = new StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                if (i == 0)
                    result.AppendLine(lines[i]); // Значение
                else
                    result.AppendLine($"<size={menuFontSize}>{lines[i]}</size>"); // Единицы
            }
            return result.ToString().TrimEnd('\n', '\r');
        }

        return text;
    }

    private string FormatTextForDisplay(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        // Просто убираем лишние \r, чтобы не было двойных переносов
        return text.Replace("\r\n", "\n").Replace("\r", "\n");
    }

    public void SetIndicatorText(string text)
    {
        if (indicatorText == null) return;
        indicatorText.text = text ?? "";
    }

    public void UpdateStatus(string status)
    {
        if (statusLine != null) statusLine.text = status;
    }

    public void UpdateTime(string time)
    {
        if (timeDisplay != null) timeDisplay.text = time;
    }

    public void UpdateBattery(string batteryIcon)
    {
        if (batteryIndicator != null) batteryIndicator.text = batteryIcon;
    }

    public void SetBacklight(bool isOn)
    {
        if (displayText != null)
            displayText.color = isOn ? textColor : textColor * 0.5f;
    }

    public void ClearDisplay()
    {
        if (displayText != null) displayText.text = "";
        if (statusLine != null) statusLine.text = "";
    }

    public bool IsInMeasurementMode => isMeasurementMode;
    public void SetDisplayContrast(int contrastPercent)
    {
        // Вычисляем альфу и сохраняем
        currentAlpha = 0.2f + (contrastPercent / 100f) * 0.8f;
        
        // Применяем ко всем элементам ПРЯМО СЕЙЧАС (чтобы видеть эффект при настройке)
        ApplyColorToAllElements();
    }

    // Вспомогательный метод применения цвета
    private void ApplyColorToAllElements()
    {
        // Создаем цвет с учетом текущей альфы
        Color c = textColor;
        c.a = currentAlpha;

        if (displayText != null) displayText.color = c;
        if (indicatorText != null) indicatorText.color = c;
        if (timeDisplay != null) timeDisplay.color = c;
        if (statusLine != null) statusLine.color = c;
        if (batteryIndicator != null) batteryIndicator.color = c;
    }
    
    public void FlashDisplay(float duration = 0.2f)
    {
        StartCoroutine(FlashRoutine(duration));
    }
    
    private System.Collections.IEnumerator FlashRoutine(float duration)
    {
        // 1. Выключаем текст (или делаем прозрачным / черным)
        // Сохраняем текущую альфу
        float oldAlpha = currentAlpha; 
    
        // "Гасим" экран (альфа = 0) или делаем инверсию цвета
        // Простой вариант: скрыть текст
        if (displayText != null) displayText.enabled = false;
    
        // Ждем
        yield return new WaitForSeconds(duration);
    
        // 2. Включаем обратно
        if (displayText != null) displayText.enabled = true;
    
        // Либо через альфу:
        // SetDisplayContrast(0); // Темный
        // yield return new WaitForSeconds(duration);
        // SetDisplayContrast((int)((oldAlpha - 0.2f)/0.8f * 100)); // Восстанавливаем (сложновато)
    }
}
