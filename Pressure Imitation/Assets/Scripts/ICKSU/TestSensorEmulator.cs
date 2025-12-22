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
    public float GetTestSensorReading(float referencePressure, string unit, bool isForwardDirection)
    {
        // 1. Базовое значение с систематическими ошибками
        float baseValue = referencePressure * gainError + offsetError;
        
        // 2. Детекция резкого изменения (сброс клапаном)
        // Если давление скакнуло более чем на 0.05 за кадр — это сброс
        float delta = Mathf.Abs(referencePressure - lastPressure);
        bool isRapidChange = delta > 0.05f;

        // 3. Расчет гистерезиса
        float hysteresisEffect = 0f;
        
        // Если это не резкий сброс И мы идем назад (обратный ход поверки)
        // То мембрана "запаздывает", показывая чуть больше
        if (!isRapidChange && !isForwardDirection)
        {
            hysteresisEffect = hysteresis;
        }
        
        // 4. Добавляем случайный шум (если разрешено и нет резкого сброса)
        float noise = 0f;
        if (_isNoiseEnabled && !isRapidChange)
        {
            noise = Random.Range(-noiseLevel, noiseLevel);
        }
        
        // 5. Итоговое значение
        float result = baseValue + hysteresisEffect + noise;
        
        // Обновляем память (для дельты в следующем кадре)
        if (referencePressure > lastPressure) isRising = true;
        else if (referencePressure < lastPressure) isRising = false;
        
        lastPressure = referencePressure;
        
        return Mathf.Max(0f, result);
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
