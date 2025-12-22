using UnityEngine;
using TMPro;
using System.Collections;
using Pressure;

public class PressureController : MonoBehaviour
{
    [Header("Text Reference")]
    [SerializeField] private TextMeshProUGUI numberText;

    [Header("Pressure Data Bridge Connection")]
    [SerializeField] private PressureDataBridge pressureBridge; // ЗАМЕНА: был ikcsuController
    
    [Header("Random Range Settings")]
    [SerializeField] private float minIncrease = 1f;
    [SerializeField] private float maxIncrease = 10f;

    [Header("Animation Settings")]
    [SerializeField] private float animationDuration = 0.5f;

    [Header("Valve References")]
    [SerializeField] private ValveController valve1;
    [SerializeField] private ValveController valve2;

    [Header("Physical Settings")]
    [SerializeField] private float pipeDiameter = 20f;
    [SerializeField] private float maxFlowRate = 10f;

    [Header("Pump Settings")]
    [SerializeField] private float optimalPumpTime = 2f;
    [SerializeField] private float minEfficiency = 0.1f;

    [Header("Spam Protection")]
    [SerializeField] private float clickCooldown = 0.1f;

    [Header("Current Value")]
    [SerializeField] private float currentNumber = 0f;
    [SerializeField] private float minValue = 0f;
    [SerializeField] private float maxValue = 100f;

    [Header("Pressure Conversion")]
    [SerializeField] private float pressureScale = 0.1f;
    [SerializeField] private bool useMPa = true;

    private float targetNumber = 0f;
    private bool isAnimating = false;
    private bool isOnCooldown = false;
    private float accumulatedPressure = 0f;
    private float lastPumpTime = 0f;

    // Свойство для получения текущего давления
    public float CurrentPressure 
    { 
        get { return currentNumber; } 
        private set { currentNumber = value; }
    }

    private void Start()
    {
        if (numberText == null)
        {
            numberText = GetComponent<TextMeshProUGUI>();
        }
        
        targetNumber = currentNumber;
        UpdateText();
        lastPumpTime = Time.time;
        
        // Инициализация связи с мостом давления
        InitializePressureBridgeConnection();
    }

    private void InitializePressureBridgeConnection()
    {
        if (pressureBridge == null)
        {
            pressureBridge = FindObjectOfType<PressureDataBridge>();
            
            if (pressureBridge == null)
            {
                Debug.LogWarning("PressureDataBridge не найден! Измерения не будут передаваться в ИКСУ.");
            }
            else
            {
                Debug.Log("PressureDataBridge найден, связь установлена");
                // Передаем себя в PressureDataBridge
                pressureBridge.SetPressureController(this);
            }
        }
    }

    private void Update()
    {
        HandlePressureFlow();
        
        if (isAnimating)
        {
            currentNumber = targetNumber;
            isAnimating = false;
            UpdateText();
        }
    }

    private void HandlePressureFlow()
    {
        if (valve1 == null || valve2 == null) return;

        float pumpValveEfficiency = CalculatePumpValveEfficiency();

        if (accumulatedPressure > 0.01f)
        {
            float pressureToTransfer = accumulatedPressure * pumpValveEfficiency * Time.deltaTime * 5f;
            pressureToTransfer = Mathf.Min(pressureToTransfer, accumulatedPressure);
            
            accumulatedPressure -= pressureToTransfer;
            targetNumber = Mathf.Clamp(targetNumber + pressureToTransfer, minValue, maxValue);
            currentNumber = targetNumber;
            UpdateText();
        }

        float pipeLeakage = CalculatePipeLeakage();
        if (pipeLeakage > 0.01f && currentNumber > 0.01f)
        {
            float pressureLoss = pipeLeakage * Time.deltaTime;
            currentNumber = Mathf.Clamp(currentNumber - pressureLoss, minValue, maxValue);
            targetNumber = currentNumber;
            UpdateText();
        }
    }

    private float CalculatePumpValveEfficiency()
    {
        float efficiency = 1f;

        if (valve1 != null && valve1.IsPumpValve)
        {
            efficiency *= valve1.GetClosureDegree();
        }

        if (valve2 != null && valve2.IsPumpValve)
        {
            efficiency *= valve2.GetClosureDegree();
        }

        return efficiency;
    }

    private float CalculatePipeLeakage()
    {
        float totalLeakage = 0f;

        if (valve1 != null && valve1.IsPipeValve && !valve1.IsFullyClosed())
        {
            float effectiveArea = CalculateEffectiveArea(valve1);
            totalLeakage += CalculateFlowRate(effectiveArea) * 0.5f;
        }

        if (valve2 != null && valve2.IsPipeValve && !valve2.IsFullyClosed())
        {
            float effectiveArea = CalculateEffectiveArea(valve2);
            totalLeakage += CalculateFlowRate(effectiveArea) * 0.5f;
        }

        return totalLeakage;
    }

    private float CalculateEffectiveArea(ValveController valve)
    {
        if (valve == null || valve.IsFullyClosed()) return 0f;

        float openness = valve.GetOpennessDegree();
        float effectiveArea = Mathf.Pow(openness, 2f);
        effectiveArea *= valve.GetPressureInfluence();

        return effectiveArea;
    }

    private float CalculateFlowRate(float effectiveArea)
    {
        float baseFlow = effectiveArea * maxFlowRate;
        float diameterFactor = pipeDiameter / 20f;
        return baseFlow * diameterFactor;
    }

    public void IncreasePressureOnce()
    {
        if (isOnCooldown) return;
        
        float timeSinceLastPump = Time.time - lastPumpTime;
        float timeEfficiency = CalculatePumpEfficiencyByTime(timeSinceLastPump);
        float pumpValveEfficiency = CalculatePumpValveEfficiency();
        float baseRandomIncrease = Random.Range(minIncrease, maxIncrease);
        float actualIncrease = baseRandomIncrease * timeEfficiency * pumpValveEfficiency;
        
        currentNumber = Mathf.Clamp(currentNumber + actualIncrease, minValue, maxValue);
        targetNumber = currentNumber;
        
        Debug.Log($"Сгенерировано давление: {actualIncrease:F2} (База: {baseRandomIncrease:F2}, Эфф. времени: {timeEfficiency:P0}, Эфф. клапанов: {pumpValveEfficiency:P0})");
        
        UpdateText();
        
        lastPumpTime = Time.time;
        StartCoroutine(CooldownCoroutine());
    }

    private float CalculatePumpEfficiencyByTime(float timeSinceLastPump)
    {
        if (timeSinceLastPump <= 0.1f) return minEfficiency;
        
        float efficiency;
        
        if (timeSinceLastPump <= optimalPumpTime)
        {
            float ratio = timeSinceLastPump / optimalPumpTime;
            efficiency = Mathf.Lerp(minEfficiency, 1f, ratio * ratio);
        }
        else
        {
            float overtime = timeSinceLastPump - optimalPumpTime;
            float penalty = Mathf.Clamp01(overtime / optimalPumpTime) * 0.5f;
            efficiency = 1f - penalty;
        }
        
        return Mathf.Clamp(efficiency, minEfficiency, 1f);
    }

    private IEnumerator CooldownCoroutine()
    {
        isOnCooldown = true;
        yield return new WaitForSeconds(clickCooldown);
        isOnCooldown = false;
    }

    private void UpdateText()
    {
        if (numberText != null)
        {
            numberText.text = currentNumber.ToString("F1") + " ед.";
        }
    }

    public void ResetPressure()
    {
        currentNumber = 0f;
        targetNumber = 0f;
        accumulatedPressure = 0f;
        lastPumpTime = Time.time;
        UpdateText();
    }
    
    // Метод для плавного изменения давления (например, от системы поверки)
    public void SetTargetPressure(float targetPressure)
    {
        targetNumber = Mathf.Clamp(targetPressure, minValue, maxValue);
        isAnimating = true;
        
        Debug.Log($"Установлено целевое давление: {targetPressure:F1}");
    }
    
    // Метод для прямого задания давления (без анимации)
    public void SetPressureDirectly(float pressure)
    {
        currentNumber = Mathf.Clamp(pressure, minValue, maxValue);
        targetNumber = currentNumber;
        UpdateText();
        
        Debug.Log($"Давление установлено напрямую: {pressure:F1}");
    }
    
    // Метод для получения давления в МПа
    public float GetPressureInMPa()
    {
        if (useMPa)
        {
            return currentNumber * pressureScale;
        }
        else
        {
            return currentNumber * pressureScale * 0.0980665f;
        }
    }
    
    // Метод для получения давления в кгс/см²
    public float GetPressureInKgfPerCm2()
    {
        float pressureInMPa = GetPressureInMPa();
        return pressureInMPa * 10.1972f;
    }
    
    // Метод для ручного выпуска давления
    public void ReleasePressure(float amount = 0.1f)
    {
        currentNumber = Mathf.Max(minValue, currentNumber - amount);
        targetNumber = currentNumber;
        UpdateText();
        
        Debug.Log($"Давление снижено на {amount:F1}, текущее: {currentNumber:F1}");
    }
    
    // Метод для проверки связи с PressureDataBridge
    public bool IsConnectedToPressureBridge()
    {
        return pressureBridge != null;
    }
    
    // Метод для принудительного поиска PressureDataBridge
    public void FindPressureBridge()
    {
        pressureBridge = FindObjectOfType<PressureDataBridge>();
        if (pressureBridge != null)
        {
            Debug.Log("PressureDataBridge найден и подключен");
            pressureBridge.SetPressureController(this);
        }
        else
        {
            Debug.LogError("PressureDataBridge не найден на сцене!");
        }
    }
}