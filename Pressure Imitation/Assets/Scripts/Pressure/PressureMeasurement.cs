using UnityEngine;
using System.Collections.Generic;
using IKCSU260.Menu;

public class PressureMeasurement : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private string[] pressureUnits = { "МПа", "кгс/см²", "bar", "psi", "кПа" };
    [SerializeField] private MenuSystem menuSystem; // Ссылка на меню

    // --- Внутренние данные ---
    private float _rawPressure = 0f; // Мгновенное физическое давление
    private float _pressureSum, _rawCurrent, _currentSum;
    private readonly Queue<float> _currentBuffer = new Queue<float>();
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
    public float CurrentCurrent { get => _currentBuffer.Count == 0 ? _rawCurrent : _currentSum / _currentBuffer.Count; set => _rawCurrent = value; } // Ток (мА)

    private int currentUnitIndex = 0;
    private bool isActive = false;
    private float updateTimer = 0f;

    // --- Инициализация ---

    public void Initialize()
    {
        if (System.Array.IndexOf(pressureUnits, "кПа") < 0)
        {
            System.Array.Resize(ref pressureUnits, pressureUnits.Length + 1);
            pressureUnits[pressureUnits.Length - 1] = "кПа";
        }
        currentUnitIndex = 0;
        _rawPressure = 0f;
        _rawCurrent = 0f; _currentBuffer.Clear(); _currentSum = 0f;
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
        _currentBuffer.Clear(); _currentSum = 0;
        _currentBuffer.Enqueue(_rawCurrent); _currentSum = _rawCurrent;
        _currentBuffer.Enqueue(_rawCurrent); _currentSum += _rawCurrent;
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
        _currentBuffer.Enqueue(_rawCurrent); _currentSum += _rawCurrent;
        while (_currentBuffer.Count > avgCount) _currentSum -= _currentBuffer.Dequeue();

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
        _rawPressure = Mathf.Max(-0.088f, _rawPressure);
        pressureBuffer.Clear(); _pressureSum = 0f;
        pressureBuffer.Enqueue(_rawPressure); _pressureSum += _rawPressure;
    }

    public void ReleasePressure(float pressureInMPa)
    {
        _rawPressure = Mathf.MoveTowards(_rawPressure, 0f, Mathf.Abs(pressureInMPa));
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
        return Laboratory.LabDefinition.Convert(value, fromUnit, toUnit);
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
