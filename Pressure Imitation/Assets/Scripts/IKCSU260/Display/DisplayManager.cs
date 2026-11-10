using System.Collections;
using TMPro;
using UnityEngine;

namespace IKCSU260.Display
{
    public class DisplayManager : MonoBehaviour
    {
        // --- ДАННЫЕ (Сериализованные поля не трогаем, чтобы не сбить настройки в Unity) ---
    
        [Header("Элементы интерфейса")]
        [SerializeField] private TextMeshProUGUI displayText;
        [SerializeField] private TextMeshProUGUI statusLine;
        [SerializeField] private TextMeshProUGUI batteryIndicator;
        [SerializeField] private TextMeshProUGUI timeDisplay;
        [SerializeField] private TextMeshProUGUI indicatorText;

        [SerializeField] private IKSULcdPresentation presentation;

        [Header("Настройки дисплея")]
        [SerializeField] private Color textColor = Color.blue;
        [SerializeField] private int menuFontSize = 18;
        // measurementFontSize удален, так как не использовался в логике, 
        // но если он нужен для обратной совместимости сериализации, можно оставить с атрибутом [HideInInspector]
        [SerializeField] private int measurementValueFontSize = 40;
    
        // Приватные настройки
        private const int SmallFontSize = 18;
        private const int MinAutoFontSize = 10;
    
        // Состояние
        public float currentAlpha = 1.0f;
        public bool IsInMeasurementMode { get; private set; } = false;

        // --- ЛОГИКА ---

        public void Initialize()
        {
            // Используем extension-методы для настройки
            statusLine.SetupStyle(SmallFontSize, GetCurrentColor(), TextAlignmentOptions.BottomLeft);
            batteryIndicator.SetupStyle(SmallFontSize, GetCurrentColor(), TextAlignmentOptions.TopRight);
            timeDisplay.SetupStyle(SmallFontSize, GetCurrentColor(), TextAlignmentOptions.TopLeft);
        
            // Настройка индикатора со специфичными якорями
            // Якоря задаются разметкой дисплея модели.
            indicatorText.SetupStyle(SmallFontSize, GetCurrentColor(), TextAlignmentOptions.BottomRight);
            if (presentation != null) presentation.Initialize();
        }

        public void DisplayText(string text, bool isMeasurement = false, bool isMenu = false)
        {
            if (displayText == null) return;

            if (isMeasurement)
            {
                ApplyMeasurementMode();
                displayText.text = DisplayStringUtils.FormatMeasurement(text);
            }
            else
            {
                ApplyMenuMode(isMenu);
                displayText.text = DisplayStringUtils.Clean(text);
            }

            displayText.fontSizeMax = isMeasurement ? measurementValueFontSize : menuFontSize;
            displayText.fontSizeMin = MinAutoFontSize;
            if (presentation != null) presentation.Present(displayText.text, isMeasurement, isMenu, GetCurrentColor());
            displayText.ForceMeshUpdate();
        }

        // --- ПРИВАТНЫЕ МЕТОДЫ ПРИМЕНЕНИЯ РЕЖИМОВ ---

        private void ApplyMeasurementMode()
        {
            IsInMeasurementMode = true;
        
            displayText.SetupMainScreenStyle(
                fontSize: measurementValueFontSize,
                style: FontStyles.Bold,
                align: TextAlignmentOptions.Center,
                margin: new Vector4(10, 10, 10, 10),
                wordWrap: true,
                autoSize: true
            );
        
            // Доп. коррекция выравнивания
            displayText.horizontalAlignment = HorizontalAlignmentOptions.Center;
            displayText.verticalAlignment = VerticalAlignmentOptions.Middle;
        
            // Обновляем цвет (на случай изменения контраста)
            displayText.color = GetCurrentColor();
        }

        private void ApplyMenuMode(bool isMenu)
        {
            IsInMeasurementMode = false;
    
            // Общие настройки цвета
            displayText.color = GetCurrentColor();

            if (isMenu)
            {
                // МЕНЮ
                displayText.SetupMainScreenStyle(
                    fontSize: menuFontSize,
                    style: FontStyles.Normal,
                    align: TextAlignmentOptions.Center,
                    margin: new Vector4(8, 12, 8, 12),
                    wordWrap: false,
                    autoSize: true
                );
            }
            else
            {
                // ИНСТРУКЦИИ / РЕЗУЛЬТАТЫ
                displayText.SetupMainScreenStyle(
                    fontSize: menuFontSize,
                    style: FontStyles.Normal,
                    align: TextAlignmentOptions.Center,
                    margin: new Vector4(8, 12, 8, 12),
                    wordWrap: true,
                    autoSize: true
                );
                displayText.fontSizeMax = menuFontSize;
                displayText.fontSizeMin = MinAutoFontSize;
            }
        }

        // --- ОБНОВЛЕНИЕ UI ---

        public void SetIndicatorText(string text) => indicatorText.SetTextSafe(presentation == null ? text : (text ?? "").Replace('▲', '↑').Replace('▼', '↓'));
        public void UpdateStatus(string status) => statusLine.SetTextSafe(presentation != null && status == "Поверка активна" && !string.IsNullOrEmpty(presentation.CalibrationStatus) ? presentation.CalibrationStatus : status);
        public void UpdateTime(string time) => timeDisplay.SetTextSafe(time);
        public void UpdateBattery(string batteryIcon) => batteryIndicator.SetTextSafe(batteryIcon);
    
        public void ClearDisplay()
        {
            displayText.SetTextSafe("");
            statusLine.SetTextSafe("");
        }

        public void SetPowerState(bool isOn) { if (presentation != null) presentation.SetPower(isOn); }

        public void SetBacklight(bool isOn)
        {
            if (displayText == null) return;
        
            if (presentation != null) presentation.SetBacklight(isOn);
            Color baseCol = textColor;
            baseCol.a = currentAlpha;
            // 0.5f - коэффициент затемнения при выключенной подсветке
            displayText.color = isOn ? baseCol : baseCol * 0.5f;
        }

        // --- КОНТРАСТ И ЭФФЕКТЫ ---

        public void SetDisplayContrast(int contrastPercent)
        {
            currentAlpha = 0.2f + (contrastPercent / 100f) * 0.8f;
            ApplyColorToAllElements();
        }

        private void ApplyColorToAllElements()
        {
            Color c = GetCurrentColor();
            displayText.SetColorSafe(c);
            statusLine.SetColorSafe(c);
            batteryIndicator.SetColorSafe(c);
            timeDisplay.SetColorSafe(c);
            indicatorText.SetColorSafe(c);
        }

        private Color GetCurrentColor()
        {
            Color c = textColor;
            c.a = currentAlpha;
            return c;
        }

        public void FlashDisplay(float duration = 0.2f)
        {
            if (presentation != null) { presentation.Flash(duration); return; }
            if (gameObject.activeInHierarchy) 
                StartCoroutine(FlashRoutine(duration));
        }

        private IEnumerator FlashRoutine(float duration)
        {
            if (displayText != null) displayText.enabled = false;
            yield return new WaitForSeconds(duration);
            if (displayText != null) displayText.enabled = true;
        }
    }
}





