using IKCSU260.MainController;
using IKCSU260.Menu;
using UnityEngine;

public class TestSensorEmulator : MonoBehaviour
{
    [Header("Характеристики поверяемого датчика")]
    [SerializeField] private float accuracy = 0.5f; // Точность ±0.5%
    [SerializeField] private float hysteresis = 0.1f; // Гистерезис
    [SerializeField] private float noiseLevel = 0.01f; // Уровень шума
    
    [Header("Калибровочные коэффициенты")]
    [SerializeField] private float gainError = 1.02f; // Ошибка усиления
    [SerializeField] private float offsetError = 0.05f; // Смещение нуля
    
    [Header("Погрешность и гистерезис")]
    [SerializeField] private float baseErrorPercent = 0.5f;  // Базовая погрешность ±0.5%
    [SerializeField] private float hysteresisPercent = 0.3f; // Гистерезис ±0.3%
    
    private float lastPressure = 0f;
    private bool isRising = true;
    
    // Новое поле: разрешение на генерацию шума
    private bool _isNoiseEnabled = true;
    
    // --- ПУБЛИЧНЫЕ МЕТОДЫ ---

    // Управление шумом извне (MainController будет включать его только при накачке)
    public void SetNoiseEnabled(bool enabled)
    {
        _isNoiseEnabled = enabled;
    }

    // Метод для получения показаний поверяемого датчика
    public float GetTestSensorReading(float referencePressure, string unit, bool isForwardPass)
    {
        // 1. Базовая погрешность (случайная для реализма)
        float baseError = (Random.Range(-1f, 1f) * baseErrorPercent / 100f) * referencePressure;
        
        float hysteresisOffset = 0f;
        if (!isForwardPass) // Обратный ход
        {
            // На обратном ходу датчик "запаздывает" — показывает значение 
            // как будто давление еще чуть выше/ниже
            hysteresisOffset = Random.Range(-1f, 1f) * hysteresisPercent / 100f * referencePressure;
        }
        
        // 3. ИТОГОВОЕ искажение
        float testReading = referencePressure + baseError + hysteresisOffset;
        
        // 4. Ограничение по диапазону (не уходим за пределы)
        var menuSystem = FindObjectOfType<MenuSystem>();
        float clamped;
        if (menuSystem != null)
        {
            var calData = menuSystem.GetCalibrationData();
            clamped = Mathf.Clamp(testReading, calData.lowerLimit, calData.upperLimit);
        }
        else
        {
            clamped = Mathf.Max(0f, testReading);
        }
        
        //  Debug.Log($"Эмуляция: Ref={referencePressure:F2}, Forward={isForwardPass}, " +
                  // $"Error={baseError:F3}, Hyst={hysteresisOffset:F3}, Test={clamped:F2}");
        
        return clamped;
    }
    
    // Метод для сброса гистерезиса
    public void ResetHysteresis()
    {
        lastPressure = 0f;
        isRising = true;
    }
    
    // Метод для настройки характеристик датчика
    public void SetSensorCharacteristics(float newAccuracy, float newHysteresis, float newNoise)
    {
        accuracy = newAccuracy;
        hysteresis = newHysteresis;
        noiseLevel = newNoise;
    }
    
    // Метод для установки калибровочных ошибок
    public void SetCalibrationErrors(float gain, float offset)
    {
        gainError = gain;
        offsetError = offset;
    }
}
