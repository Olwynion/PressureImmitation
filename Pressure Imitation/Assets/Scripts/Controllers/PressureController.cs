using UnityEngine;
using TMPro;
using System.Collections;
using Pressure;

public class PressureController : MonoBehaviour
{
    [Header("Text Reference")]
    [SerializeField] private TextMeshProUGUI numberText;

    [Header("Pressure Data Bridge Connection")]
    [SerializeField] private PressureDataBridge pressureBridge;
    
    [Header("Random Range Settings")]
    [SerializeField] private float minIncrease = 1f;
    [SerializeField] private float maxIncrease = 10f;

    [Header("Animation Settings")]
    [SerializeField] private float animationDuration = 0.5f;

    [Header("Valve References")]
    [SerializeField] private ValveController pumpValve;
    public ValveController ReliefValve => pumpValve;
    [SerializeField] private ValveController pipeValve;

    [Header("Physical Settings")]
    [SerializeField] private float pipeDiameter = 20f;
    [SerializeField] private float maxFlowRate = 10f;
    [SerializeField] private float baseLeakRate = 5f;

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

    public bool VacuumMode { get; private set; }
    public bool SupportsVacuum => _laboratoryMode && minValue < 0f;
    private bool _laboratoryMode;
    private Laboratory.LabWorkbench _workbench;
    public float PassivePressureChangeMpa { get; private set; }
    public void BindLaboratory(Laboratory.LabWorkbench workbench) => _workbench = workbench;
    private float targetNumber = 0f;
    private bool isAnimating = false;
    private float _animStartValue;
    private float _animTimer;
    private bool isOnCooldown = false;
    private float lastPumpTime = 0f;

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
        
        InitializePressureBridgeConnection();
    }

    private void InitializePressureBridgeConnection()
    {
        if (pressureBridge == null)
        {
            pressureBridge = FindObjectOfType<PressureDataBridge>();
            if (pressureBridge != null)
            {
                pressureBridge.SetPressureController(this);
            }
        }
    }

    private void Update()
    {
        HandlePressureFlow();
        
        if (isAnimating)
        {
            if (animationDuration > 0f)
            {
                _animTimer += Time.deltaTime;
                float t = Mathf.Clamp01(_animTimer / animationDuration);
                currentNumber = Mathf.Lerp(_animStartValue, targetNumber, t);
                UpdateText();
                if (t >= 1f)
                {
                    currentNumber = targetNumber;
                    isAnimating = false;
                    UpdateText();
                }
            }
            else
            {
                currentNumber = targetNumber;
                isAnimating = false;
                UpdateText();
            }
        }
        
        if (pressureBridge != null)
        {
            pressureBridge.UpdatePressure();
        }
    }

    private void HandlePressureFlow()
    {
        PassivePressureChangeMpa = 0f;
        float pipeLeakage = CalculatePipeLeakage();
        if (pipeLeakage > 0.01f && Mathf.Abs(currentNumber) > 0f)
        {
            float pressureLoss = pipeLeakage * Time.deltaTime;
            float previous = currentNumber;
            currentNumber = Mathf.MoveTowards(currentNumber, 0f, pressureLoss);
            PassivePressureChangeMpa = (currentNumber - previous) * pressureScale;
            targetNumber = currentNumber;
            UpdateText();
        }
    }

    private float CalculatePipeLeakage()
    {
        float totalLeakage = 0f;

        if (_laboratoryMode)
        {
            float pumpOpening = pumpValve != null ? pumpValve.GetOpennessDegree() : 0f;
            // Ветвь герметичного датчика не сбрасывает давление в атмосферу.
            return pumpOpening * baseLeakRate;
        }

        if (pipeValve != null && pipeValve.IsPipeValve && !pipeValve.IsLaboratoryBranch)
        {
            // Чем больше ОТКРЫТ клапан, тем больше утечка
            float openness = pipeValve.GetOpennessDegree();
            totalLeakage = openness * baseLeakRate;
        }

        return totalLeakage;
    }

    private float CalculatePumpValveEfficiency()
    {
        float efficiency = 1f;

        if (pumpValve != null && pumpValve.IsPumpValve)
        {
            // Чем больше ЗАКРЫТ клапан, тем лучше качает
            // Полностью закрыт (1) = 100% эффективности
            // Полностью открыт (0) = 0% эффективности
            float closure = pumpValve.GetClosureDegree();
            efficiency = closure;
        }

        return Mathf.Clamp(efficiency, 0.05f, 1f);
    }

    public void IncreasePressureOnce()
    {
        if (isOnCooldown) return;
        
        float timeSinceLastPump = Time.time - lastPumpTime;
        float timeEfficiency = CalculatePumpEfficiencyByTime(timeSinceLastPump);
        float pumpValveEfficiency = CalculatePumpValveEfficiency();
        float baseRandomIncrease = Random.Range(minIncrease, maxIncrease);
        float actualIncrease = baseRandomIncrease * timeEfficiency * pumpValveEfficiency;
        
        currentNumber = Mathf.Clamp(currentNumber + (VacuumMode ? -actualIncrease : actualIncrease), minValue, maxValue);
        targetNumber = currentNumber;
        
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
            numberText.text = _laboratoryMode ? (GetPressureInMPa() * 1000f).ToString("F1") + " кПа" : currentNumber.ToString("F1") + " ед.";
        }
    }

    public void ResetPressure()
    {
        isAnimating = false;
        currentNumber = 0f;
        targetNumber = 0f;
        lastPumpTime = Time.time;
        UpdateText();
    }
    
    public void SetTargetPressure(float targetPressure)
    {
        targetNumber = Mathf.Clamp(targetPressure, minValue, maxValue);
        _animStartValue = currentNumber;
        _animTimer = 0f;
        isAnimating = true;
    }
    
    public void SetPressureDirectly(float pressure)
    {
        isAnimating = false;
        currentNumber = Mathf.Clamp(pressure, minValue, maxValue);
        targetNumber = currentNumber;
        UpdateText();
    }
    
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
    
    public float GetPressureInKgfPerCm2()
    {
        float pressureInMPa = GetPressureInMPa();
        return pressureInMPa * 10.1972f;
    }
    
    public float GetCurrentPressure()
    {
        return currentNumber;
    }
    
    public void ReleasePressure(float amount = 0.1f)
    {
        currentNumber = Mathf.MoveTowards(currentNumber, 0f, Mathf.Abs(amount));
        targetNumber = currentNumber;
        UpdateText();
    }

    public void ConfigureLaboratory(bool vacuum)
    {
        _laboratoryMode = true;
        useMPa = true; pressureScale = 0.001f;
        minValue = vacuum ? -88f : 0f; maxValue = 600f;
        minIncrease = 3f; maxIncrease = 12f; baseLeakRate = 15f;
        VacuumMode = false;
        if (pipeValve != null) pipeValve.SetClosureDegree(1f);
        if (pumpValve != null) pumpValve.SetClosureDegree(1f);
        ResetPressure();
    }

    public void SetVacuumMode(bool vacuum)
    {
        VacuumMode = _laboratoryMode && minValue < 0f && vacuum;
    }

    public void AdjustPressureMpa(float amount)
    {
        if (!Laboratory.LabDefinition.Finite(amount)) return;
        float scale = pressureScale * (useMPa ? 1f : 0.0980665f);
        if (scale <= 0f) return;
        SetPressureDirectly(currentNumber + amount / scale);
    }

    public void VentTowardsZero(float mpa)
    {
        float scale = pressureScale * (useMPa ? 1f : 0.0980665f);
        if (scale > 0f) ReleasePressure(Mathf.Abs(mpa) / scale);
    }
    
    public bool IsConnectedToPressureBridge()
    {
        return pressureBridge != null;
    }
    
    public void FindPressureBridge()
    {
        pressureBridge = FindObjectOfType<PressureDataBridge>();
        if (pressureBridge != null)
        {
            pressureBridge.SetPressureController(this);
        }
    }
}
