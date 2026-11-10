using UnityEngine;
using System.Collections.Generic;
using IKCSU260.Menu;

public class PressureMeasurement : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private string[] pressureUnits = { "МПа", "кгс/см²", "bar", "psi" };
    [SerializeField] private MenuSystem menuSystem; // Ссылка на меню

    // --- Внутренние данные ---
    private float _rawPressure = 0f; // Мгновенное физическое давление
    private float _pressureSum;
    private Queue<float> pressureBuffer = new Queue<float>(); // Буфер для сглаживания
    
    // --- Публичные свойства ---
    
    // Возвращает СГЛАЖЕННОЕ давление
    public float CurrentPressure 
    {
        get 
        {
            if (pressureBuffer.Count == 0) return _rawPressure;
            return _pressureSum / pressureBuffer.Count;
        }
        set 
        {
            _rawPressure = value;
            pressureBuffer.Clear(); _pressureSum = 0f;
            pressureBuffer.Enqueue(value); _pressureSum += value;
        }
    }

    public string BaseUnit { get; private set; } = "МПа";
    public float CurrentCurrent { get; set; } // Ток (мА)

    private int currentUnitIndex = 0;
    private bool isActive = false;
    private float updateTimer = 0f;

    // --- Инициализация ---

    public void Initialize()
    {
        currentUnitIndex = 0;
        _rawPressure = 0f;
        pressureBuffer.Clear(); _pressureSum = 0f;
        isActive = false;
        
        if (menuSystem == null) 
            menuSystem = FindObjectOfType<MenuSystem>();
    }

    // --- Управление состоянием ---

    public bool IsActive() // Метод, который вы потеряли
    {
        return isActive;
    }

    public void StartMeasurement()
    {
        isActive = true;
        updateTimer = 0f;
        pressureBuffer.Clear(); _pressureSum = 0f;
        pressureBuffer.Enqueue(_rawPressure); _pressureSum += _rawPressure;
    }

    public void StopMeasurement()
    {
        isActive = false;
    }

    // --- Основной цикл обновления ---

    public void UpdateMeasurement(float deltaTime)
    {
        if (!isActive) return;

        updateTimer += deltaTime;
        if (updateTimer < 0.05f) return; // 20 Гц
        updateTimer = 0f;

        // 1. Получаем настройку усреднения
        int avgCount = 10; 
        if (menuSystem != null) avgCount = menuSystem.GetSettings().averaging;
        if (avgCount < 1) avgCount = 1;
        if (avgCount > 100) avgCount = 100;

        // 2. Пишем в буфер
        pressureBuffer.Enqueue(_rawPressure); _pressureSum += _rawPressure;

        // 3. Чистим старое
        while (pressureBuffer.Count > avgCount)
        {
            _pressureSum -= pressureBuffer.Dequeue();
        }
    }

    // --- Методы управления давлением (для совместимости) ---

    // Метод, который вызывает PressureDataBridge (установка значения в МПа)
    public void SetPressure(float pressureInMPa)
    {
        _rawPressure = pressureInMPa;
        // Мы не чистим буфер, чтобы сохранить плавность перехода, если данные идут потоком
    }

    public void ResetPressure()
    {
        _rawPressure = 0f;
        pressureBuffer.Clear(); _pressureSum = 0f;
        pressureBuffer.Enqueue(0f);
    }

    public void AddPressure(float pressureInMPa)
    {
        _rawPressure += pressureInMPa;
        if (_rawPressure < 0) _rawPressure = 0;
        pressureBuffer.Clear(); _pressureSum = 0f;
        pressureBuffer.Enqueue(_rawPressure); _pressureSum += _rawPressure;
    }

    public void ReleasePressure(float pressureInMPa)
    {
        _rawPressure -= pressureInMPa;
        if (_rawPressure < 0) _rawPressure = 0;
        pressureBuffer.Clear(); _pressureSum = 0f;
        pressureBuffer.Enqueue(_rawPressure); _pressureSum += _rawPressure;
    }

    public bool IsPressureInRange(float min, float max)
    {
        float p = CurrentPressure;
        return p >= min && p <= max;
    }

    // --- Конвертация и отображение ---

    public string GetDisplayText()
    {
        float val = CurrentPressure; // Берем сглаженное
        float displayValue = ConvertToCurrentUnit(val);
        string unit = GetCurrentUnit();

        // Точность из настроек
        int precision = 3;
        if (menuSystem != null) precision = menuSystem.GetSettings().precision;
        
        return displayValue.ToString("F" + precision) + " " + unit;
    }

    public void CycleUnits()
    {
        currentUnitIndex = (currentUnitIndex + 1) % pressureUnits.Length;
    }

    public string GetCurrentUnit()
    {
        return pressureUnits[currentUnitIndex];
    }
    
    public int GetCurrentUnitIndex()
    {
        return currentUnitIndex;
    }

    public string GetAllUnits() // Если где-то используется
    {
        return string.Join(",", pressureUnits);
    }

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

    // Универсальный конвертер (используется и тут, и в MainController)
    public float ConvertPressure(float value, string fromUnit, string toUnit)
    {
        // 1. В МПа
        float valMPa = value;
        if (fromUnit == "кгс/см²" || fromUnit == "кгс/см2") valMPa = value * 0.0980665f;
        else if (fromUnit == "bar") valMPa = value * 0.1f;
        else if (fromUnit == "psi") valMPa = value * 0.00689476f;
        
        // 2. В Целевую
        if (toUnit == "МПа") return valMPa;
        if (toUnit == "кгс/см²" || toUnit == "кгс/см2") return valMPa * 10.1972f;
        if (toUnit == "bar") return valMPa * 10f;
        if (toUnit == "psi") return valMPa * 145.038f;
        
        return valMPa;
    }

    private float ConvertToCurrentUnit(float pressureInMPa)
    {
        return ConvertPressure(pressureInMPa, BaseUnit, GetCurrentUnit());
    }
    
    // Метод для обратной совместимости, если кто-то вызывает ConvertFromCurrentUnit
    public float ConvertFromCurrentUnit(float pressure)
    {
        return ConvertPressure(pressure, GetCurrentUnit(), BaseUnit);
    }
}
