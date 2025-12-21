using UnityEngine;

public class PressureMeasurement : MonoBehaviour
{
    [Header("Настройки измерения")]
    [SerializeField] private string[] pressureUnits = { "МПа", "кгс/см²", "bar", "psi" };
    [SerializeField] private float currentPressure = 0f;
    public float CurrentPressure => currentPressure;
    public string BaseUnit => "МПа";
    public float CurrentCurrent  { get; private set; }  // мА, считывается из входа
    
    private int currentUnitIndex = 0;
    private bool isActive = false;
    private float updateTimer = 0f;
    
    public void Initialize()
    {
        currentUnitIndex = 0;
        currentPressure = 0f;
        isActive = false;
    }
    
    public void StartMeasurement()
    {
        isActive = true;
        updateTimer = 0f;
    }
    
    public void StopMeasurement()
    {
        isActive = false;
    }
    
    public void UpdateMeasurement(float deltaTime)
    {
        if (!isActive) return;
    
        updateTimer += deltaTime;
        if (updateTimer >= 0.5f)
        {
            updateTimer = 0f;

            // Давление у нас хранится в МПа (BaseUnit)
            float pressureMPa = currentPressure;

            // Переводим в кгс/см² (как в методике для АИР‑10, диапазон 0–6 кгс/см²)
            float pressureKgf = ConvertPressure(pressureMPa, "МПа", "кгс/см²");

            // Диапазон поверяемого датчика: 0..6 кгс/см²
            float pLower = 0f;
            float pUpper = 6f;
            float span   = pUpper - pLower;

            // Нормированная доля диапазона (0..1)
            float k = 0f;
            if (span > 0.0001f)
                k = Mathf.Clamp01((pressureKgf - pLower) / span);

            // Выходной ток поверяемого датчика (4–20 мА)
            CurrentCurrent = 4f + 16f * k;
        }
    }
    
    public void CycleUnits()
    {
        currentUnitIndex = (currentUnitIndex + 1) % pressureUnits.Length;
    }
    
    public string GetDisplayText()
    {
        float displayValue = ConvertToCurrentUnit(currentPressure);
        string unit = GetCurrentUnit();
        
        // Форматируем в зависимости от величины
        if (displayValue >= 1000)
            return $"{displayValue:F0}\n{unit}";
        else if (displayValue >= 100)
            return $"{displayValue:F1}\n{unit}";
        else if (displayValue >= 10)
            return $"{displayValue:F2}\n{unit}";
        else
            return $"{displayValue:F3}\n{unit}";
    }
    
    private float ConvertToCurrentUnit(float pressureInMPa)
    {
        switch (GetCurrentUnit())
        {
            case "кгс/см²": return pressureInMPa * 10.1972f;
            case "bar": return pressureInMPa * 10f;
            case "psi": return pressureInMPa * 145.038f;
            default: return pressureInMPa;
        }
    }
    
    // Обратное преобразование: из текущих единиц в МПа
    private float ConvertFromCurrentUnit(float pressure)
    {
        switch (GetCurrentUnit())
        {
            case "кгс/см²": return pressure / 10.1972f;
            case "bar": return pressure / 10f;
            case "psi": return pressure / 145.038f;
            default: return pressure;
        }
    }
    
    public void SetPressure(float pressureInMPa)
    {
        currentPressure = pressureInMPa;
    }
    
    // Метод для установки давления в текущих единицах
    public void SetPressureInCurrentUnit(float pressure)
    {
        currentPressure = ConvertFromCurrentUnit(pressure);
    }
    
    // Метод для получения давления в МПа
    public float GetCurrentPressure()
    {
        return currentPressure;
    }
    
    // Метод для получения давления в текущих единицах
    public float GetCurrentPressureInDisplayUnits()
    {
        return ConvertToCurrentUnit(currentPressure);
    }
    
    // Метод для получения давления в конкретных единицах
    public float GetPressureInUnit(string unit)
    {
        switch (unit)
        {
            case "кгс/см²": return currentPressure * 10.1972f;
            case "bar": return currentPressure * 10f;
            case "psi": return currentPressure * 145.038f;
            case "МПа": return currentPressure;
            default: return currentPressure;
        }
    }
    
    // Метод для конвертации между единицами
    public float ConvertPressure(float value, string fromUnit, string toUnit)
    {
        // Сначала конвертируем в МПа
        float pressureInMPa;
        switch (fromUnit)
        {
            case "кгс/см²": pressureInMPa = value / 10.1972f; break;
            case "bar": pressureInMPa = value / 10f; break;
            case "psi": pressureInMPa = value / 145.038f; break;
            case "МПа": pressureInMPa = value; break;
            default: pressureInMPa = value; break;
        }
        
        // Затем конвертируем в целевую единицу
        switch (toUnit)
        {
            case "кгс/см²": return pressureInMPa * 10.1972f;
            case "bar": return pressureInMPa * 10f;
            case "psi": return pressureInMPa * 145.038f;
            case "МПа": return pressureInMPa;
            default: return pressureInMPa;
        }
    }
    
    public string GetCurrentUnit() => pressureUnits[currentUnitIndex];
    
    // Метод для установки конкретной единицы измерения
    public void SetUnit(string unit)
    {
        for (int i = 0; i < pressureUnits.Length; i++)
        {
            if (pressureUnits[i] == unit)
            {
                currentUnitIndex = i;
                break;
            }
        }
    }
    
    // Метод для получения индекса текущей единицы
    public int GetCurrentUnitIndex() => currentUnitIndex;
    
    // Метод для получения всех доступных единиц
    public string[] GetAllUnits() => pressureUnits;
    
    public bool IsActive => isActive;
    
    // Метод для сброса давления
    public void ResetPressure()
    {
        currentPressure = 0f;
    }
    
    // Метод для добавления давления (например, при накачке)
    public void AddPressure(float pressureInMPa)
    {
        currentPressure += pressureInMPa;
        if (currentPressure < 0) currentPressure = 0;
    }
    
    // Метод для уменьшения давления (например, при сбросе)
    public void ReleasePressure(float pressureInMPa)
    {
        currentPressure -= pressureInMPa;
        if (currentPressure < 0) currentPressure = 0;
    }
    
    // Метод для проверки, находится ли давление в определенном диапазоне
    public bool IsPressureInRange(float minPressureMPa, float maxPressureMPa)
    {
        return currentPressure >= minPressureMPa && currentPressure <= maxPressureMPa;
    }
    
    // Метод для форматированного вывода давления с указанным количеством знаков
    public string GetFormattedPressure(int decimalPlaces = 2)
    {
        float displayValue = ConvertToCurrentUnit(currentPressure);
        string unit = GetCurrentUnit();
        return $"{displayValue.ToString($"F{decimalPlaces}")} {unit}";
    }
}