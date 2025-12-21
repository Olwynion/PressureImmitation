using UnityEngine;

public class TestSensorEmulator : MonoBehaviour
{
    [Header("Характеристики поверяемого датчика")]
    [SerializeField] private float accuracy = 0.5f; // Точность ±0.5%
    [SerializeField] private float hysteresis = 0.1f; // Гистерезис
    [SerializeField] private float noiseLevel = 0.01f; // Уровень шума
    
    [Header("Калибровочные коэффициенты")]
    [SerializeField] private float gainError = 1.02f; // Ошибка усиления 2%
    [SerializeField] private float offsetError = 0.05f; // Смещение нуля
    
    private float lastPressure = 0f;
    private bool isRising = true;
    
    // Метод для получения показаний поверяемого датчика
    public float GetTestSensorReading(float referencePressure, string unit, bool isForwardDirection)
    {
        // Базовое значение с ошибкой усиления и смещения
        float baseValue = referencePressure * gainError + offsetError;
        
        // Добавляем гистерезис в зависимости от направления
        float hysteresisEffect = isRising == isForwardDirection ? 0f : hysteresis;
        
        // Добавляем случайный шум
        float noise = Random.Range(-noiseLevel, noiseLevel);
        
        // Итоговое значение
        float result = baseValue + hysteresisEffect + noise;
        
        // Запоминаем последнее давление для гистерезиса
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