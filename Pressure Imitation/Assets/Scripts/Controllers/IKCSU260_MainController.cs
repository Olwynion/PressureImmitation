using UnityEngine;
using System;
using System.Text;
using Random = UnityEngine.Random;

public class IKCSU260_MainController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private IKCSU260_DisplayManager displayManager;
    [SerializeField] private IKCSU260_MenuSystem menuSystem;
    [SerializeField] private IKCSU260_InputHandler inputHandler;
    [SerializeField] private PressureMeasurement pressureMeasurement;
    [SerializeField] private PressureDataBridge pressureBridge;

    [Header("Эмуляция")]
    [SerializeField] private TestSensorEmulator testSensorEmulator;

    // --- Флаги и состояния ---
    private bool isPowerOn = false;
    private bool isBacklightOn = true;
    private bool isArchiving = false;
    private bool isEditingNumber = false;
    private bool isEditingRange = false;
    private bool editingUpperLimit = false;
    private const string BASE_PRESSURE_UNIT = "МПа";
    
    // Защита от рекурсии в RenderMenu
    private bool _isRenderingMenu = false;
    
    private float _displayUpdateTimer = 0f;
    private float _cachedSimulatedCurrent = 4f; 
    private const float UPDATE_INTERVAL = 0.3f; // Частота обновления экрана (0.3с = комфортно для глаз)

    private string currentInput;
    private DateTime currentTime;

    public enum AppState
    {
        Off,
        MainMenu,
        Measurement,
        Calibration,
        Editing,
        RangeSetup,
        CalibrationProcess
    }

    private AppState currentState = AppState.Off;

    private void Start()
    {
        InitializeSystems();
        SetupEventHandlers();
    }

    private void Update()
    {
        if (!isPowerOn) return;

        FixMenuState();
        UpdateTime();

        if (pressureMeasurement.IsActive)
        {
            pressureMeasurement.UpdateMeasurement(Time.deltaTime);
        }

        // Режим измерения: обновляем постоянно
        if (currentState == AppState.Measurement)
        {
            displayManager.DisplayText(pressureMeasurement.GetDisplayText(), true, false);
        }
    
        // !!! ДОБАВИТЬ ЭТО !!!
        // Режим ПОВЕРКИ: обновляем экран постоянно, чтобы видеть "живое" давление
        else if (currentState == AppState.CalibrationProcess)
        {
            UpdateCalibrationDisplay(); 
        }

        if (pressureBridge != null)
        {
            pressureBridge.UpdatePressure();
        }
    }

    private void InitializeSystems()
    {
        displayManager.Initialize();
        menuSystem.Initialize();
        inputHandler.Initialize();
        pressureMeasurement.Initialize();
        currentTime = DateTime.Now;
        UpdateBatteryIndicator();
    }

    private void SetupEventHandlers()
    {
        inputHandler.OnPowerButton += TogglePower;
        inputHandler.OnBacklightButton += ToggleBacklight;
        inputHandler.OnArchiveButton += ToggleArchive;
        
        inputHandler.OnUpButton += HandleUpButton;
        inputHandler.OnDownButton += HandleDownButton;
        inputHandler.OnEnterButton += HandleEnterButton;
        inputHandler.OnEscapeButton += HandleEscapeButton;
        
        inputHandler.OnNextStepButton += HandleNextStepButton;
        inputHandler.OnSpecialButton += HandleSpecialButton;
        inputHandler.OnFastButton += HandleFastButton;
        
        inputHandler.OnDigitButton += HandleDigitButton;
        inputHandler.OnMinusButton += HandleMinusButton;
        inputHandler.OnShiftButton += HandleShiftButton;
    }

    // --------------------------------------------------------------------------
    // ГЛАВНЫЙ МЕТОД ОТРИСОВКИ (Safe Render)
    // --------------------------------------------------------------------------
    private void RenderMenu()
    {
        if (_isRenderingMenu) return;
        _isRenderingMenu = true;
        try
        {
            // Если мы в results-mode -> это "текст" (autoSize), иначе -> "меню" (fixed size)
            bool isResults = menuSystem.IsInResultsMode;
            bool isMenu = !isResults; 
            
            // Вызываем DisplayText с 3 аргументами: text, isMeasurement, isMenu
            displayManager.DisplayText(menuSystem.GetCurrentDisplayText(), false, isMenu);
            
            // Индикатор страниц или 1/4
            displayManager.SetIndicatorText(menuSystem.GetIndicatorText());
        }
        finally
        {
            _isRenderingMenu = false;
        }
    }

    // --- Обработчики кнопок ---

    private void TogglePower()
    {
        isPowerOn = !isPowerOn;

        if (isPowerOn)
        {
            currentState = AppState.MainMenu;
            isEditingRange = false;
            isEditingNumber = false;
            currentInput = "";
            menuSystem.ResetToMainMenu();
            
            RenderMenu();
            displayManager.UpdateStatus("Готов к работе");
        }
        else
        {
            currentState = AppState.Off;
            isEditingRange = false;
            isEditingNumber = false;
            currentInput = "";
            pressureMeasurement.StopMeasurement();
            displayManager.ClearDisplay();
            displayManager.UpdateStatus("");
        }
    }

    private void ToggleBacklight()
    {
        isBacklightOn = !isBacklightOn;
        displayManager.SetBacklight(isBacklightOn);
    }

    private void ToggleArchive()
    {
        isArchiving = !isArchiving;
        displayManager.UpdateStatus(isArchiving ? "АРХИВ ВКЛ" : "");
    }

    private void HandleUpButton()
    {
        if (currentState == AppState.MainMenu || currentState == AppState.Calibration || currentState == AppState.CalibrationProcess)
        {
            // Если открыты результаты - листаем их всегда
            if (menuSystem.IsInResultsMode)
            {
                menuSystem.NavigateUp();
                RenderMenu();
                displayManager.UpdateStatus("Результаты");
                return;
            }

            // Если идет поверка (и не результаты) - блокируем листание меню
            if (currentState == AppState.CalibrationProcess) 
                return;

            menuSystem.NavigateUp();
            RenderMenu();
            displayManager.UpdateStatus("Навигация");
            return;
        }

        if (currentState == AppState.RangeSetup)
        {
            editingUpperLimit = !editingUpperLimit;
            var calData = menuSystem.GetCalibrationData();
            currentInput = editingUpperLimit ? calData.upperLimit.ToString("F1") : calData.lowerLimit.ToString("F1");
            UpdateRangeSetupDisplay();
        }
    }

    private void HandleDownButton()
    {
        if (currentState == AppState.MainMenu || currentState == AppState.Calibration || currentState == AppState.CalibrationProcess)
        {
            if (menuSystem.IsInResultsMode)
            {
                menuSystem.NavigateDown();
                RenderMenu();
                displayManager.UpdateStatus("Результаты");
                return;
            }

            if (currentState == AppState.CalibrationProcess) 
                return;

            menuSystem.NavigateDown();
            RenderMenu();
            displayManager.UpdateStatus("Навигация");
            return;
        }

        if (currentState == AppState.RangeSetup)
        {
            editingUpperLimit = !editingUpperLimit;
            var calData = menuSystem.GetCalibrationData();
            currentInput = editingUpperLimit ? calData.upperLimit.ToString("F1") : calData.lowerLimit.ToString("F1");
            UpdateRangeSetupDisplay();
        }
    }

    private void HandleEnterButton()
    {
        if (menuSystem.IsInResultsMode) 
        {
            // Можно ничего не делать, или (опционально) листать страницу вперед
            // Но лучше просто игнорировать, чтобы не запускать скрытые пункты меню
            return; 
        }
        
        switch (currentState)
        {
            case AppState.MainMenu:
                HandleMenuSelection();
                break;
            case AppState.Calibration:
                HandleCalibrationMenuSelection();
                break;
            case AppState.RangeSetup:
                HandleRangeSetupEnter();
                break;
            case AppState.Editing:
                CompleteNumberEditing();
                break;
            case AppState.CalibrationProcess:
                // В процессе поверки Enter записывает точку
                RecordCalibrationPoint();
                break;
        }
    }

    private void HandleEscapeButton()
    {
        switch (currentState)
        {
            case AppState.Measurement:
                ExitMeasurementMode();
                break;

            case AppState.MainMenu:
            case AppState.Calibration:
                if (menuSystem.GoBack())
                {
                    RenderMenu();
                    displayManager.UpdateStatus("Назад");
                }
                break;

            case AppState.Editing:
                isEditingNumber = false;
                currentState = AppState.MainMenu;
                RenderMenu();
                break;

            case AppState.RangeSetup:
                currentState = AppState.Calibration;
                isEditingRange = false;
                RenderMenu();
                displayManager.UpdateStatus("Отмена");
                break;

            case AppState.CalibrationProcess:
                // Прерывание поверки
                currentState = AppState.Calibration;
                menuSystem.GetCalibrationData().isCalibrationActive = false;
                RenderMenu();
                displayManager.UpdateStatus("Поверка прервана");
                break;
        }
    }

    private void HandleMenuSelection()
    {
        string selectedId = menuSystem.GetSelectedItemId();
        switch (selectedId)
        {
            case "Давление":
                StartPressureMeasurement();
                break;
            case "Поверка ПД":
                EnterCalibrationMode();
                break;
            default:
                if (menuSystem.SelectCurrentItem())
                {
                    RenderMenu();
                    displayManager.UpdateStatus("Выбрано");
                }
                break;
        }
    }

    private void HandleCalibrationMenuSelection()
    {
        string selectedId = menuSystem.GetSelectedItemId();
        switch (selectedId)
        {
            case "Пределы диапазона":
                EnterRangeSetupMode();
                break;
            case "Начать поверку":
                StartCalibrationProcess();
                break;
            case "Результаты":
                ShowCalibrationResults();
                break;
            default:
                if (menuSystem.SelectCurrentItem())
                {
                    RenderMenu();
                    displayManager.UpdateStatus("Выбрано");
                }
                break;
        }
    }

    // --- Режимы работы ---

    internal void StartPressureMeasurement()
    {
        currentState = AppState.Measurement;
        pressureMeasurement.StartMeasurement();
        // В режиме измерения вызываем DisplayText(..., true, false)
        displayManager.ApplyMeasurementDisplaySettings();
        displayManager.UpdateStatus("ИЗМЕРЕНИЕ");
    }

    private void ExitMeasurementMode()
    {
        currentState = AppState.MainMenu;
        pressureMeasurement.StopMeasurement();
        menuSystem.ResetToMainMenu();
        RenderMenu();
        displayManager.UpdateStatus("");
    }

    private void EnterCalibrationMode()
    {
        currentState = AppState.Calibration;
        if (menuSystem.SelectCurrentItem())
        {
            RenderMenu();
            displayManager.UpdateStatus("Режим поверки");
        }
    }

    private void EnterRangeSetupMode()
    {
        currentState = AppState.RangeSetup;
        isEditingRange = true;
        editingUpperLimit = false;
        currentInput = "";
        
        UpdateRangeSetupDisplay();
        displayManager.UpdateStatus("Ввод пределов");
    }

    private void HandleRangeSetupEnter()
    {
        // Логика ввода пределов (упрощенно)
        if (float.TryParse(currentInput, out float value))
        {
            var calData = menuSystem.GetCalibrationData();
            if (editingUpperLimit)
            {
                calData.upperLimit = value;
                // Завершаем ввод
                UpdateCalibrationPointsForNewRange(calData.lowerLimit, value);
                currentState = AppState.Calibration;
                isEditingRange = false;
                RenderMenu();
                displayManager.UpdateStatus("Пределы сохранены");
            }
            else
            {
                calData.lowerLimit = value;
                editingUpperLimit = true; // переходим к upper
                currentInput = calData.upperLimit.ToString("F1");
                UpdateRangeSetupDisplay();
            }
        }
        else if (string.IsNullOrEmpty(currentInput))
        {
            // Если пустой ввод - просто переключаем поле
            editingUpperLimit = !editingUpperLimit;
            var calData = menuSystem.GetCalibrationData();
            currentInput = editingUpperLimit ? calData.upperLimit.ToString("F1") : calData.lowerLimit.ToString("F1");
            UpdateRangeSetupDisplay();
        }
    }

    private void UpdateRangeSetupDisplay()
    {
        var calData = menuSystem.GetCalibrationData();
        string editingText = editingUpperLimit ? "Верхний предел:" : "Нижний предел:";
        string navHint = editingUpperLimit ? "(↑↓ для смены)" : "(↑↓ для смены)";
        
        string displayText = $"УСТАНОВКА ПРЕДЕЛОВ\n\n" +
                             $"НПИ: {calData.lowerLimit:F1} {calData.testSensorUnit}\n" +
                             $"ВПИ: {calData.upperLimit:F1} {calData.testSensorUnit}\n\n" +
                             $"{editingText} {currentInput}\n" +
                             $"{navHint}\n" +
                             $"Enter - ввод, Esc - отмена";

        // Это не меню и не измерение, это экран ввода -> isMeasurement=false, isMenu=false (autoSize)
        displayManager.DisplayText(displayText, false, false);
    }

    private void UpdateCalibrationPointsForNewRange(float lower, float upper)
    {
        var calData = menuSystem.GetCalibrationData();
        // Очищаем старые
        calData.calibrationPoints.Clear();
    
        // Генерируем 6 точек (0%, 20%, 40%, 60%, 80%, 100%) или 5, как у вас принято
        // В вашем коде было 7 точек (включая края)
        float range = upper - lower;
        int pointsCount = 6; // или 5, или 10 - сколько нужно по методике
    
        for (int i = 0; i <= pointsCount; i++) // <= чтобы включить верхнюю границу
        {
            float p = lower + (range * i / (float)pointsCount);
            calData.calibrationPoints.Add(new IKCSU260_MenuSystem.CalibrationPoint { targetPressure = p });
        }
    }

    private void StartCalibrationProcess()
    {
        currentState = AppState.CalibrationProcess;
        var calData = menuSystem.GetCalibrationData();

        // ВСЕГДА пересоздаем точки перед новой поверкой, чтобы гарантировать их наличие
        // (даже если они были, лучше начать с чистых, чтобы индекс 0 был валиден)
        if (calData.calibrationPoints == null) 
            calData.calibrationPoints = new System.Collections.Generic.List<IKCSU260_MenuSystem.CalibrationPoint>();
        
        // Используем текущие пределы для генерации точек
        UpdateCalibrationPointsForNewRange(calData.lowerLimit, calData.upperLimit);

        // Сбрасываем флаги и индексы
        calData.isCalibrationActive = true;
        calData.currentCalibrationStep = 0;

        // Запускаем
        pressureMeasurement.StartMeasurement();
        UpdateCalibrationDisplay();
    }
    
    // IKCSU260_MainController.cs
    private void UpdateCalibrationDisplay()
    {
        var calData = menuSystem.GetCalibrationData();

        // --- Проверки безопасности ---
        if (calData == null || calData.calibrationPoints == null || calData.calibrationPoints.Count == 0)
        {
            currentState = AppState.Calibration;
            displayManager.DisplayText(menuSystem.GetCurrentDisplayText(), false, true);
            return;
        }

        if (!calData.isCalibrationActive)
        {
            currentState = AppState.Calibration;
            displayManager.DisplayText(menuSystem.GetCurrentDisplayText(), false, true);
            return;
        }

        if (calData.currentCalibrationStep >= calData.calibrationPoints.Count)
            calData.currentCalibrationStep = calData.calibrationPoints.Count - 1;

        // --- Логика стабилизации и эмуляции ---
        
        // Получаем чистое физическое давление (оно нужно всегда для расчетов)
        float rawPressure = pressureMeasurement.CurrentPressure; // МПа
        float cleanPressureInTestUnits = pressureMeasurement.ConvertPressure(
            rawPressure,
            pressureMeasurement.BaseUnit,
            calData.testSensorUnit
        );

        // Таймер обновления "грязных" данных (чтобы шум не скакал каждый кадр)
        _displayUpdateTimer += Time.deltaTime;

        if (_displayUpdateTimer >= UPDATE_INTERVAL)
        {
            _displayUpdateTimer = 0f;

            // 1. Спрашиваем эмулятор (добавляем шум и погрешность)
            var ptCurrent = calData.calibrationPoints[calData.currentCalibrationStep];
            bool isForward = !ptCurrent.forwardCompleted;
            
            float dirtyPressure = testSensorEmulator.GetTestSensorReading(
                cleanPressureInTestUnits, 
                calData.testSensorUnit, 
                isForward
            );

            // 2. Пересчитываем в ток
            float pLow = calData.lowerLimit;
            float pUp = calData.upperLimit;
            float pSp = pUp - pLow;
            if (pSp < 0.0001f) pSp = 1f;

            float k_emu = Mathf.Clamp01((dirtyPressure - pLow) / pSp);
            
            // 3. Сохраняем в кэш и применяем
            // (Для 4-20 мА)
            _cachedSimulatedCurrent = 4f + (16f * k_emu);
            pressureMeasurement.CurrentCurrent = _cachedSimulatedCurrent;
        }
        else
        {
            // В паузах между обновлениями держим старое значение тока (чтобы цифры стояли)
            // Но! Если давление РЕЗКО изменилось (качаем помпой), нам нужно сдвинуть показания,
            // сохраняя старую ошибку (шум).
            
            // Упрощенный вариант: просто держим значение.
            // При интервале 0.2-0.3с задержка будет незаметна глазу при накачке.
            pressureMeasurement.CurrentCurrent = _cachedSimulatedCurrent;
        }

        // --- Отрисовка интерфейса ---

        var pt = calData.calibrationPoints[calData.currentCalibrationStep];
        string direction = pt.forwardCompleted ? "ОБРАТНЫЙ ХОД" : "ПРЯМОЙ ХОД";
        int step  = calData.currentCalibrationStep + 1;
        int total = calData.calibrationPoints.Count;

        // 1) Эталонное фактическое давление (Ref Fact)
        // Используем rawPressure (свежее), но конвертируем для дисплея
        float refPressureDisplay = pressureMeasurement.ConvertPressure(
            rawPressure,
            pressureMeasurement.BaseUnit,
            calData.refSensorUnit
        );
        string refStr = refPressureDisplay.ToString("F4");

        // 2) Целевая точка (Ref Zad)
        float targetRef = pressureMeasurement.ConvertPressure(
            pt.targetPressure,
            calData.testSensorUnit,
            calData.refSensorUnit
        );
        string targetRefStr = targetRef.ToString("F3");

        // 3) Измеренный ток (уже стабилизированный)
        float measuredCurrent = pressureMeasurement.CurrentCurrent; 
        string curStr = measuredCurrent.ToString("F2");

        // 4) Давление поверяемого датчика Pизм (рассчитываем из тока)
        float pLower = calData.lowerLimit;
        float pUpper = calData.upperLimit;
        float pSpan  = pUpper - pLower;

        float pMeas = pLower;
        if (calData.outputSignal == "4-20 мА" || calData.outputSignal == "4-20" || true) // true для упрощения, если один тип
        {
            float k = Mathf.Clamp01((measuredCurrent - 4f) / 16f);
            pMeas = pLower + pSpan * k;
        }
        string pMeasStr = pMeas.ToString("F4");

        // 5) Погрешность (относительно эталона)
        // Pизм (с шумом) минус Pэталон (чистый)
        float absErr = Mathf.Abs(pMeas - cleanPressureInTestUnits);
        float errPercent = (pSpan > 0.0001f) ? (absErr / pSpan * 100f) : 0f;
        string errStr = errPercent.ToString("F2");

        string text =
            $"Поверка ЭПД ({direction})\n" +
            $"Точка {step}/{total}\n\n" +
            $"Рэт. зад.: {targetRefStr} {calData.refSensorUnit}\n" +
            $"Рэт. факт: {refStr} {calData.refSensorUnit}\n" +
            $"Iизм:      {curStr} мА\n" +
            $"Pизм:      {pMeasStr} {calData.testSensorUnit}\n" +
            $"Погр.:     {errStr}%\n";

        displayManager.DisplayText(text, false, false);
        displayManager.UpdateStatus("Поверка активна");
    }
    
    private float ConvertPressure(float value, string fromUnit, string toUnit)
    {
        if (Mathf.Approximately(value, 0f) || fromUnit == toUnit)
            return value;

        float valueInMPa;

        switch (fromUnit)
        {
            case "МПа":     valueInMPa = value; break;
            case "кгс/см²": valueInMPa = value * 0.0980665f; break;
            case "bar":     valueInMPa = value * 0.1f;        break;
            case "psi":     valueInMPa = value * 0.00689476f; break;
            default:        valueInMPa = value;               break;
        }

        switch (toUnit)
        {
            case "МПа":     return valueInMPa;
            case "кгс/см²": return valueInMPa / 0.0980665f;
            case "bar":     return valueInMPa / 0.1f;
            case "psi":     return valueInMPa / 0.00689476f;
            default:        return valueInMPa;
        }
    }
    
    private void RecordCalibrationPoint()
    {
        var calData = menuSystem.GetCalibrationData();
        if (calData == null || !calData.isCalibrationActive) return;

        // Проверка на выход за пределы массива
        if (calData.currentCalibrationStep >= calData.calibrationPoints.Count) return;

        // --- 1. ЭТАЛОН (Ref) ---
        // Это "истинное" давление, которое сейчас в системе (создано помпой)
        float rawPressure = pressureMeasurement.CurrentPressure;
    
        // Переводим его в единицы поверяемого датчика для корректного сравнения (например, в кгс/см2)
        float refVal = pressureMeasurement.ConvertPressure(
            rawPressure, 
            pressureMeasurement.BaseUnit, 
            calData.testSensorUnit
        );

        // --- 2. ПОВЕРЯЕМЫЙ (Test) ---
        // Имитируем работу датчика АИР-10.
        // Датчик берет "Истину" (refVal) и добавляет к ней свою внутреннюю погрешность.
        // isForward определяет направление (для гистерезиса)
        bool isForward = !calData.calibrationPoints[calData.currentCalibrationStep].forwardCompleted;
    
        float testVal = testSensorEmulator.GetTestSensorReading(
            refVal, 
            calData.testSensorUnit, 
            isForward
        );

        // --- 3. ЗАПИСЬ ---
        // Сохраняем пару: Точный Эталон vs Искаженный Тест
        menuSystem.SetCalibrationValue(refVal, testVal);

        // Обновляем экран (переход к следующей точке)
        UpdateCalibrationDisplay();
    }

    private void ShowCalibrationResults()
    {
        menuSystem.EnterResultsMode();
        RenderMenu(); // Теперь RenderMenu корректно обработает isInResultsMode
        displayManager.UpdateStatus("Просмотр результатов");
    }

    // --- Остальные обработчики ---

    private void HandleNextStepButton()
    {
        if (currentState == AppState.Measurement)
        {
            pressureMeasurement.CycleUnits();
            // isMeasurement=true
            displayManager.DisplayText(pressureMeasurement.GetDisplayText(), true, false);
            displayManager.UpdateStatus(pressureMeasurement.GetCurrentUnit());
        }
        else if (currentState == AppState.CalibrationProcess)
        {
            // Кнопка "Next" может дублировать запись точки или пропускать
            RecordCalibrationPoint(); 
        }
    }

    private void HandleSpecialButton() { /* ... */ }
    
    private void HandleFastButton()
    {
        if (currentState == AppState.CalibrationProcess)
            RecordCalibrationPoint();
    }

    private void HandleDigitButton(int digit)
    {
        if (currentState == AppState.RangeSetup || currentState == AppState.Editing)
        {
            currentInput += digit.ToString();
            if (currentState == AppState.RangeSetup) UpdateRangeSetupDisplay();
        }
    }

    private void HandleMinusButton() { /* ... */ }

    private void HandleShiftButton()
    {
        if (!isEditingRange && !isEditingNumber)
            return;

        if (!string.IsNullOrEmpty(currentInput))
        {
            // Откидываем один разряд
            currentInput = currentInput.Substring(0, currentInput.Length - 1);
        }

        // Если всё стерли – показываем 0
        string displayValue = string.IsNullOrEmpty(currentInput) ? "0" : currentInput;

        if (isEditingRange)
        {
            // Меню "Пределы диапазона"
            displayManager.DisplayText(
                $"Пределы диапазона\n\n{displayValue}",
                false,
                false
            );
        }
        else if (isEditingNumber)
        {
            // Общий ввод числа
            displayManager.DisplayText(displayValue, false, false);
        }
    }

    private void CompleteNumberEditing() { /* ... */ }

    private void UpdateTime()
    {
        currentTime = currentTime.AddSeconds(Time.deltaTime);
        displayManager.UpdateTime(currentTime.ToString("HH:mm"));
    }

    private void UpdateBatteryIndicator()
    {
        displayManager.UpdateBattery("100%");
    }

    private void FixMenuState()
    {
        // Синхронизация состояний если вдруг разошлись
        if (menuSystem.IsInResultsMode && currentState != AppState.Calibration)
        {
            currentState = AppState.Calibration;
        }
    }

    public void StartCalibration() => StartCalibrationProcess();
    public void StopCalibration() 
    {
        currentState = AppState.Calibration;
        menuSystem.GetCalibrationData().isCalibrationActive = false;
        pressureMeasurement.StopMeasurement();
    }
    public bool IsCalibrationActive() => menuSystem.GetCalibrationData().isCalibrationActive;
    public AppState GetCurrentState() => currentState;
}
