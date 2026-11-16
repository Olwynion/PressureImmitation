using System;
using System.Collections.Generic;
using System.Text;
using IKCSU260.Display;
using IKCSU260.Input;
using IKCSU260.Menu;
using Pressure;
using UnityEngine;

namespace IKCSU260.MainController
{
    public class MainController : MonoBehaviour
    {
        #region Inspector References
        [Header("Ссылки")]
        [SerializeField]
        public DisplayManager displayManager;
        [SerializeField] private MenuSystem menuSystem;
        [SerializeField] private InputHandler inputHandler;
        [SerializeField] private PressureMeasurement pressureMeasurement;
        [SerializeField] private PressureDataBridge pressureBridge;

        [Header("Эмуляция")]
        [SerializeField] private TestSensorEmulator testSensorEmulator;
        #endregion

        #region Constants & Fields
        private const float DISPLAY_UPDATE_INTERVAL = 0.3f;
        
        // Флаги состояния
        private bool isPowerOn = false;
        private bool isBacklightOn = true;
        private bool isEditingRange = false;
        private bool editingUpperLimit = false;
        private bool isEditingNumber = false; 

        // Переменные времени выполнения
        private AppState currentState = AppState.Off;
        private string currentInput = "";
        private string tempInputString = ""; 
        
        private float _displayUpdateTimer = 0f;
        private float _cachedSimulatedCurrent = 4f;
        private float messageTimer = 0f;
        
        private bool _isRenderingMenu = false;

        private int archiveScrollIndex = 0;
        private int selectedArchiveIndex = 0;
        private MenuSystem.ArchiveRecord currentRecord = null;
        public MenuSystem.EmulationData emulationData;
        #endregion

        #region Enums
        public enum AppState
        {
            Off, MainMenu, Measurement, Calibration, RangeSetup, CalibrationProcess, 
            Editing, ArchiveList, ArchiveRecordView, InfoView, TemporaryMessage,
            SetupAverage, SetupPrecision, SetupTime, SetupDate, SetupContrast
        }
        #endregion

        #region Unity Lifecycle
        private void Start()
        {
            InitializeSystems();
            SetupEventHandlers();
        }

        private void Update()
        {
            // ГЛАВНОЕ: Если выключено, ничего не обновляем!
            if (!isPowerOn) return;

            ValidateState();
            UpdateDeviceTime();
            UpdateMeasurementLogic();
            HandleTemporaryMessage();
            UpdateRealtimeDisplay();
        }
        #endregion

        #region Initialization
        private void InitializeSystems()
        {
            if (pressureBridge == null) pressureBridge = FindObjectOfType<PressureDataBridge>();
            displayManager.Initialize();
            if (menuSystem.CurrentNode == null) menuSystem.Initialize();
            inputHandler.Initialize();
            pressureMeasurement.Initialize();
            if (Application.isPlaying) Laboratory.LabWorkbench.Ensure(menuSystem);
            
            // --- ПОЛНАЯ ОЧИСТКА ПРИ СТАРТЕ ---
            isPowerOn = false;
            currentState = AppState.Off;
            
            displayManager.SetBacklight(false); 
            displayManager.ClearDisplay();
            displayManager.UpdateStatus("");
            displayManager.SetIndicatorText(""); // Скрываем стрелочки
            displayManager.UpdateTime("");       // Скрываем время
            displayManager.UpdateBattery("");    // Скрываем батарейку
        }

        private void SetupEventHandlers()
        {
            inputHandler.OnPowerButton += TogglePower;
            inputHandler.OnBacklightButton += ToggleBacklight;
            inputHandler.OnArchiveButton += HandleArchiveButton;
            inputHandler.OnUpButton += HandleUpButton;
            inputHandler.OnDownButton += HandleDownButton;
            inputHandler.OnEnterButton += HandleEnterButton;
            inputHandler.OnEscapeButton += HandleEscapeButton;
            inputHandler.OnNextStepButton += HandleNextStepButton;
            inputHandler.OnSpecialButton += () => { };
            inputHandler.OnFastButton += HandleFastButton;
            inputHandler.OnDigitButton += HandleDigitButton;
            inputHandler.OnMinusButton += HandleMinusButton;
            inputHandler.OnShiftButton += HandleShiftButton;
        }
        #endregion

        #region Main Loop Logic
        private void ValidateState()
        {
            if (menuSystem.IsInResultsMode && currentState != AppState.Calibration)
            {
                currentState = AppState.Calibration;
            }
        }

        private void UpdateDeviceTime()
        {
            // Обновляем время ТОЛЬКО если включено (проверка в Update уже есть)
            DateTime devTime = menuSystem.GetDeviceTime();
            displayManager.UpdateTime(devTime.ToString("HH:mm"));
        }

        private void UpdateMeasurementLogic()
        {
            if (pressureMeasurement.IsActive())
            {
                pressureMeasurement.UpdateMeasurement(Time.deltaTime);
            }
            if (pressureBridge != null)
            {
                // Мост обновляется контроллером давления один раз за кадр.
            }
        }

        private void HandleTemporaryMessage()
        {
            if (currentState == AppState.TemporaryMessage)
            {
                messageTimer -= Time.deltaTime;
                if (messageTimer <= 0)
                {
                    currentState = AppState.MainMenu;
                    RenderMenu();
                }
            }
        }

        private void UpdateRealtimeDisplay()
        {
            if (currentState == AppState.TemporaryMessage) return;

            if (currentState == AppState.Measurement)
            {
                if (menuSystem.Laboratory != null && (pressureBridge == null || !pressureBridge.HasSample))
                    displayManager.DisplayText("НЕТ СВЯЗИ\nПодключите эталон\nЖурнал [J]", false, false);
                else displayManager.DisplayText(pressureMeasurement.GetDisplayText(), true, false);
            }
            else if (currentState == AppState.CalibrationProcess)
            {
                UpdateCalibrationDisplay();
            }
        }
        #endregion

        #region Rendering

        public void RenderMenu()
        {
            if (_isRenderingMenu || !isPowerOn || currentState == AppState.TemporaryMessage) return;
            
            _isRenderingMenu = true;
            try
            {
                switch (currentState)
                {
                    case AppState.ArchiveList:
                        RenderArchiveList();
                        break;
                    case AppState.ArchiveRecordView:
                        RenderArchiveRecord();
                        break;
                    case AppState.SetupAverage:
                        RenderSetupInput("Усреднение", "Введите [1..100]:", tempInputString);
                        break;
                    case AppState.SetupPrecision:
                        RenderSetupInput("Точность", "Введите [0..4]:", tempInputString);
                        break;
                    case AppState.SetupTime:
                        RenderTimeSetup();
                        break;
                    case AppState.SetupDate:
                        RenderDateSetup();
                        break;
                    case AppState.SetupContrast:
                        RenderContrastSetup();
                        break;
                    case AppState.InfoView:
                        displayManager.DisplayText("О приборе\nИКСУ-260Ex\nSW 1.2 PCB 1.3\nwww.elemer.ru", false, false);
                        break;
                    case AppState.RangeSetup:
                        break;
                    case AppState.Off:
                        break;
                    default:
                        RenderStandardMenu();
                        break;
                }
            }
            finally
            {
                _isRenderingMenu = false;
            }
        }

        private void RenderStandardMenu()
        {
            bool isResults = menuSystem.IsInResultsMode;
            string text = menuSystem.GetCurrentDisplayText();
            string indicators = menuSystem.GetIndicatorText();
            
            displayManager.DisplayText(text, false, !isResults);
            displayManager.SetIndicatorText(indicators);
        }

        private void RenderArchiveList()
        {
            var records = menuSystem.GetArchiveRecords();
            if (records.Count == 0)
            {
                displayManager.DisplayText("АРХИВ ПУСТ", false, false);
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("АРХИВ ЗАПИСЕЙ");

            int end = Mathf.Min(archiveScrollIndex + 4, records.Count);
            for (int i = archiveScrollIndex; i < end; i++)
            {
                string prefix = (i == selectedArchiveIndex) ? ">" : " ";
                var r = records[i];
                sb.AppendLine($"{prefix} {r.timestamp:dd.MM HH:mm} {r.title}");
            }

            string arrows = "";
            if (archiveScrollIndex > 0) arrows += "▲";
            if (end < records.Count) arrows += "▼";

            displayManager.DisplayText(sb.ToString(), false, true);
            displayManager.SetIndicatorText(arrows);
        }

        private void RenderArchiveRecord()
        {
            if (currentRecord == null) return;
            string view = $"ЗАПИСЬ #{currentRecord.id}\n" +
                          $"{currentRecord.timestamp:dd.MM.yyyy HH:mm}\n" +
                          "----------------\n" +
                          currentRecord.fullData;
            displayManager.DisplayText(view, false, false);
        }

        private void RenderSetupInput(string title, string subtitle, string value)
        {
            displayManager.DisplayText($"{title}\n{subtitle}\n> {value}", false, false);
        }

        private void RenderTimeSetup()
        {
            string t = tempInputString.PadRight(6, '_');
            string tFmt = $"{t[0]}{t[1]}:{t[2]}{t[3]}:{t[4]}{t[5]}";
            displayManager.DisplayText($"Время\n{tFmt}", false, false);
        }

        private void RenderDateSetup()
        {
            string d = tempInputString.PadRight(8, '_');
            if (d.Length < 8) d = new string('_', 8);
            string dFmt = $"{d[0]}{d[1]}.{d[2]}{d[3]}.{d[4]}{d[5]}{d[6]}{d[7]}";
            displayManager.DisplayText($"Дата\n{dFmt}", false, false);
        }

        private void RenderContrastSetup()
        {
            int contrast = menuSystem.GetSettings().contrast;
            displayManager.DisplayText($"Контраст: {contrast}%\nНажмите Вверх/Вниз\nдля изменения", false, false);
        }
        
        private void UpdateRangeSetupDisplay()
        {
            var calData = menuSystem.GetCalibrationData();
            string editingText = editingUpperLimit ? "Верхний предел:" : "Нижний предел:";
            string navHint = "(↑↓ для смены)";
            
            string text = $"УСТАНОВКА ПРЕДЕЛОВ\n\n" +
                          $"НПИ: {calData.lowerLimit:F1} {calData.testSensorUnit}\n" +
                          $"ВПИ: {calData.upperLimit:F1} {calData.testSensorUnit}\n\n" +
                          $"{editingText} {currentInput}\n" +
                          $"{navHint}\n" +
                          $"Enter - ввод, Esc - отмена";

            displayManager.DisplayText(text, false, false);
        }

        private void UpdateCalibrationDisplay()
        {
            var calData = menuSystem.GetCalibrationData();
            if (calData == null || !calData.isCalibrationActive || calData.calibrationPoints == null)
            {
                currentState = AppState.Calibration;
                RenderMenu();
                return;
            }

            var laboratory = menuSystem.Laboratory;
            if (laboratory != null && (pressureBridge == null || !pressureBridge.HasSample))
            {
                displayManager.DisplayText("НЕТ СВЯЗИ\nПодключите эталон\nЖурнал [J]", false, false); return;
            }
            if (laboratory != null && laboratory.Phase == Laboratory.LabPhase.Hold)
            {
                displayManager.DisplayText($"ВЫДЕРЖКА\nЭт: {pressureBridge.ReferencePressure:0.###} {laboratory.Definition.Unit}\nПри {laboratory.Definition.HoldPressure} {laboratory.Definition.Unit}\n{laboratory.HoldElapsed:0}/300 с · ×{laboratory.TimeScale:0}", false, false);
                displayManager.UpdateStatus("Выдержка непрерывная"); return;
            }
            if (laboratory != null && laboratory.Definition.Mechanical)
            {
                displayManager.DisplayText($"Поверка МПД\nТочка {laboratory.Index + 1}/{laboratory.Rows.Count} {(laboratory.IsBackward ? "ОБРАТНЫЙ" : "ПРЯМОЙ")}\nЗад: {laboratory.Target:0.###} {laboratory.Definition.Unit}\nЭт: {pressureMeasurement.ConvertPressure(pressureMeasurement.CurrentPressure, "МПа", laboratory.Definition.ReferenceUnit):0.###} {laboratory.Definition.ReferenceUnit}\nСтрелку → журнал [J]", false, false);
                return;
            }
            int stepIndex = Mathf.Clamp(calData.currentCalibrationStep, 0, calData.calibrationPoints.Count - 1);
            var pt = calData.calibrationPoints[stepIndex];

            float rawPressure = pressureMeasurement.CurrentPressure;
            float cleanPressureInTestUnits = pressureBridge != null && pressureBridge.HasSample ? pressureBridge.ReferencePressure : pressureMeasurement.ConvertPressure(rawPressure, pressureMeasurement.BaseUnit, calData.testSensorUnit);

            UpdateSimulatedCurrent(calData, cleanPressureInTestUnits, pt);

            int precision = menuSystem.GetSettings().precision;
            string fmt = "F" + precision;

            float refPressureDisplay = pressureMeasurement.ConvertPressure(
                rawPressure, pressureMeasurement.BaseUnit, calData.refSensorUnit);
            float targetRef = pressureMeasurement.ConvertPressure(
                pt.targetPressure, calData.testSensorUnit, calData.refSensorUnit);
            
            float pSpan = calData.upperLimit - calData.lowerLimit;
            float pMeas = Laboratory.LabDefinition.PressureFromCurrent(_cachedSimulatedCurrent, calData.lowerLimit, calData.upperLimit, calData.outputSignal);

            float absErr = Mathf.Abs(pMeas - cleanPressureInTestUnits);
            float errPercent = (Mathf.Abs(pSpan) > 0.0001f) ? (absErr / pSpan * 100f) : 0f;

            string direction = pt.forwardCompleted ? "ОБРАТНЫЙ ХОД" : "ПРЯМОЙ ХОД";
            
            string text = $"Поверка ЭПД ({direction})\n" +
                          $"Точка {stepIndex + 1}/{calData.calibrationPoints.Count}\n\n" +
                          $"Рэт. зад.: {targetRef.ToString(fmt)} {calData.refSensorUnit}\n" +
                          $"Рэт. факт: {refPressureDisplay.ToString(fmt)} {calData.refSensorUnit}\n" +
                          $"Iизм:      {_cachedSimulatedCurrent:F2} мА\n" +
                          $"Pизм:      {pMeas.ToString(fmt)} {calData.testSensorUnit}\n" +
                          $"Погр.:     {errPercent:F2}%\n";

            displayManager.DisplayText(text, false, false);
            displayManager.UpdateStatus(laboratory != null && !laboratory.ConnectionsReady ? "Проверьте соединения" : "Поверка активна");
        }

        private void UpdateSimulatedCurrent(
            MenuSystem.CalibrationData calData, 
            float cleanPressure, 
            MenuSystem.CalibrationPoint pt)
        {
            if (pressureBridge != null && pressureBridge.HasSample)
                _cachedSimulatedCurrent = pressureBridge.CurrentCurrent;
            pressureMeasurement.CurrentCurrent = _cachedSimulatedCurrent;
        }
        #endregion

        #region Input Handlers
        private void TogglePower()
        {
            isPowerOn = !isPowerOn;
            displayManager.SetPowerState(isPowerOn);
            if (isPowerOn)
            {
                currentState = AppState.MainMenu;
                isEditingRange = false;
                isEditingNumber = false;
                currentInput = "";
                menuSystem.ResetToMainMenu();
                
                isBacklightOn = true;
                displayManager.SetBacklight(true);
                displayManager.SetDisplayContrast(menuSystem.GetSettings().contrast);
                displayManager.UpdateStatus("Готов к работе");
                UpdateBatteryIndicator(); // Показываем батарейку при включении
                RenderMenu();
            }
            else
            {
                currentState = AppState.Off;
                menuSystem.Laboratory?.Cancel();
                menuSystem.GetCalibrationData().isCalibrationActive = false;
                pressureMeasurement.StopMeasurement();
                
                // ПОЛНАЯ ОЧИСТКА ЭКРАНА
                displayManager.ClearDisplay();
                displayManager.UpdateStatus("");
                displayManager.SetIndicatorText(""); // Убираем стрелки 1/6
                displayManager.UpdateTime("");       // Убираем часы
                displayManager.UpdateBattery("");    // Убираем батарейку
                displayManager.SetBacklight(false);
            }
        }

        private void ToggleBacklight()
        {
            if (!isPowerOn) return; 
            isBacklightOn = !isBacklightOn;
            displayManager.SetBacklight(isBacklightOn);
        }

        private void HandleArchiveButton()
        {
            if (currentState != AppState.Measurement) return;

            float rawPressure = pressureMeasurement.CurrentPressure;
            string currentUnit = pressureMeasurement.GetCurrentUnit();
            float convertedPressure = pressureMeasurement.ConvertPressure(
                rawPressure, pressureMeasurement.BaseUnit, currentUnit);

            string pStr = convertedPressure.ToString("F" + menuSystem.GetSettings().precision);

            StringBuilder fullData = new StringBuilder();
            fullData.AppendLine($"Дата: {menuSystem.GetDeviceTime():dd.MM.yyyy HH:mm:ss}");
            fullData.AppendLine("Режим: Давление");
            fullData.AppendLine($"Значение: {pStr} {currentUnit}");

            menuSystem.AddToArchive("Измерение", $"{pStr} {currentUnit}", fullData.ToString());
            displayManager.FlashDisplay(0.15f);
        }

        private void HandleUpButton() => HandleNavigation(true);
        private void HandleDownButton() => HandleNavigation(false);

        private void HandleNavigation(bool up)
        {
            if (currentState == AppState.ArchiveList)
            {
                NavigateArchiveList(up);
            }
            else if (currentState == AppState.ArchiveRecordView)
            {
                NavigateArchiveRecord(up);
            }
            else if (currentState == AppState.SetupContrast)
            {
                ChangeContrast(up);
            }
            else if (currentState == AppState.RangeSetup)
            {
                editingUpperLimit = !editingUpperLimit;
                var calData = menuSystem.GetCalibrationData();
                currentInput = editingUpperLimit ? calData.upperLimit.ToString("F1") : calData.lowerLimit.ToString("F1");
                UpdateRangeSetupDisplay();
            }
            else if (currentState == AppState.MainMenu || currentState == AppState.Calibration)
            {
                if (up) menuSystem.NavigateUp(); else menuSystem.NavigateDown();
                RenderMenu();
                displayManager.UpdateStatus(menuSystem.IsInResultsMode ? "Результаты" : "Навигация");
            }
        }

        private void NavigateArchiveList(bool up)
        {
            var list = menuSystem.GetArchiveRecords();
            if (list.Count == 0) return;

            if (up)
            {
                if (selectedArchiveIndex > 0) selectedArchiveIndex--;
                if (selectedArchiveIndex < archiveScrollIndex) archiveScrollIndex = selectedArchiveIndex;
            }
            else
            {
                if (selectedArchiveIndex < list.Count - 1) selectedArchiveIndex++;
                if (selectedArchiveIndex >= archiveScrollIndex + 4) archiveScrollIndex = selectedArchiveIndex - 3;
            }
            RenderMenu();
        }

        private void NavigateArchiveRecord(bool up)
        {
            var records = menuSystem.GetArchiveRecords();
            if (records.Count == 0) return;

            int idx = records.IndexOf(currentRecord);
            idx = up ? (idx - 1) : (idx + 1);
            
            if (idx < 0) idx = records.Count - 1;
            if (idx >= records.Count) idx = 0;

            selectedArchiveIndex = idx;
            EnterArchiveRecordView(records[idx]);
        }

        private void ChangeContrast(bool increase)
        {
            var s = menuSystem.GetSettings();
            s.contrast = Mathf.Clamp(s.contrast + (increase ? 5 : -5), 0, 100);
            displayManager.SetDisplayContrast(s.contrast);
            RenderMenu();
        }

        private void HandleEnterButton()
        {
            if (menuSystem.IsInResultsMode) return;

            switch (currentState)
            {
                case AppState.ArchiveList:
                    var list = menuSystem.GetArchiveRecords();
                    if (selectedArchiveIndex < list.Count) EnterArchiveRecordView(list[selectedArchiveIndex]);
                    break;
                case AppState.SetupAverage:
                    TryApplySettingsInput(val => menuSystem.GetSettings().averaging = Mathf.Clamp(val, 1, 100));
                    break;
                case AppState.SetupPrecision:
                    TryApplySettingsInput(val => menuSystem.GetSettings().precision = Mathf.Clamp(val, 0, 4));
                    break;
                case AppState.SetupTime:
                    TryApplyTimeInput();
                    break;
                case AppState.SetupDate:
                    TryApplyDateInput();
                    break;
                case AppState.SetupContrast:
                case AppState.InfoView:
                    GoBackToMenu();
                    break;
                case AppState.RangeSetup:
                    HandleRangeSetupEnter();
                    break;
                case AppState.CalibrationProcess:
                    RecordCalibrationPoint();
                    break;
                case AppState.MainMenu:
                    HandleMenuSelection();
                    break;
                case AppState.Calibration:
                    HandleCalibrationMenuSelection();
                    break;
                case AppState.Editing:
                    break;
            }
        }

        private void TryApplySettingsInput(Action<int> applyAction)
        {
            if (int.TryParse(tempInputString, out int val))
            {
                applyAction(val);
                GoBackToMenu();
            }
        }

        private void TryApplyTimeInput()
        {
            if (tempInputString.Length == 6 &&
                int.TryParse(tempInputString.Substring(0, 2), out int hh) &&
                int.TryParse(tempInputString.Substring(2, 2), out int mm) &&
                int.TryParse(tempInputString.Substring(4, 2), out int ss))
            {
                if (hh < 24 && mm < 60 && ss < 60)
                {
                    DateTime cur = menuSystem.GetDeviceTime();
                    DateTime newT = new DateTime(cur.Year, cur.Month, cur.Day, hh, mm, ss);
                    menuSystem.GetSettings().timeOffset = newT - DateTime.Now;
                    GoBackToMenu();
                }
            }
        }

        private void TryApplyDateInput()
        {
            if (tempInputString.Length == 8 &&
                int.TryParse(tempInputString.Substring(0, 2), out int dd) &&
                int.TryParse(tempInputString.Substring(2, 2), out int MM) &&
                int.TryParse(tempInputString.Substring(4, 4), out int yyyy))
            {
                try
                {
                    DateTime cur = menuSystem.GetDeviceTime();
                    DateTime newD = new DateTime(yyyy, MM, dd, cur.Hour, cur.Minute, cur.Second);
                    menuSystem.GetSettings().timeOffset = newD - DateTime.Now;
                    GoBackToMenu();
                }
                catch { /* Invalid Date */ }
            }
        }

        private void HandleMenuSelection()
        {
            string id = menuSystem.GetSelectedItemId();
            if (id == "Давление") StartPressureMeasurement();
            else if (id == "Поверка ПД") EnterCalibrationMode();
            else if (menuSystem.SelectCurrentItem()) { RenderMenu(); displayManager.UpdateStatus("Выбрано"); }
        }

        private void HandleCalibrationMenuSelection()
        {
            string id = menuSystem.GetSelectedItemId();
            switch (id)
            {
                case "Пределы диапазона": EnterRangeSetupMode(); break;
                case "Начать поверку": StartCalibrationProcess(); break;
                case "Результаты": 
                    menuSystem.EnterResultsMode(); 
                    RenderMenu(); 
                    displayManager.UpdateStatus("Результаты"); 
                    break;
                default:
                    if (menuSystem.SelectCurrentItem()) { RenderMenu(); displayManager.UpdateStatus("Выбрано"); }
                    break;
            }
        }

        private void HandleEscapeButton()
        {
            switch (currentState)
            {
                case AppState.ArchiveRecordView:
                    EnterArchiveList();
                    break;
                case AppState.ArchiveList:
                case AppState.SetupAverage:
                case AppState.SetupPrecision:
                case AppState.SetupTime:
                case AppState.SetupDate:
                case AppState.SetupContrast:
                case AppState.InfoView:
                    tempInputString = "";
                    GoBackToMenu();
                    break;
                case AppState.Measurement:
                    currentState = AppState.MainMenu;
                    pressureMeasurement.StopMeasurement();
                    menuSystem.ResetToMainMenu();
                    RenderMenu();
                    displayManager.UpdateStatus("");
                    break;
                case AppState.MainMenu:
                case AppState.Calibration:
                    if (menuSystem.GoBack()) RenderMenu();
                    break;
                case AppState.RangeSetup:
                case AppState.CalibrationProcess:
                    if (currentState == AppState.CalibrationProcess) menuSystem.Laboratory?.Cancel();
                    currentState = AppState.Calibration;
                    isEditingRange = false;
                    menuSystem.GetCalibrationData().isCalibrationActive = false;

                    RenderMenu();
                    break;
                case AppState.Editing:
                    isEditingNumber = false;
                    currentState = AppState.MainMenu;
                    RenderMenu();
                    break;
            }
        }

        private void HandleDigitButton(int digit)
        {
            if (IsSetupState())
            {
                int maxLen = currentState switch {
                    AppState.SetupAverage => 3,
                    AppState.SetupPrecision => 1,
                    AppState.SetupTime => 6,
                    AppState.SetupDate => 8,
                    _ => 10
                };

                if (tempInputString.Length < maxLen)
                {
                    tempInputString += digit.ToString();
                    RenderMenu();
                }
            }
            else if (currentState == AppState.RangeSetup || currentState == AppState.Editing)
            {
                currentInput += digit.ToString();
                if (currentState == AppState.RangeSetup) UpdateRangeSetupDisplay();
            }
        }

        private void HandleMinusButton()
        {
            if (currentState != AppState.RangeSetup && currentState != AppState.Editing) return;
            currentInput = currentInput.StartsWith("-") ? currentInput.Substring(1) : "-" + currentInput;
            if (currentState == AppState.RangeSetup) UpdateRangeSetupDisplay();
        }

        private void HandleShiftButton()
        {
            if (IsSetupState())
            {
                if (tempInputString.Length > 0)
                {
                    tempInputString = tempInputString.Substring(0, tempInputString.Length - 1);
                    RenderMenu();
                }
            }
            else if (isEditingRange || isEditingNumber)
            {
                if (currentInput.Length > 0)
                {
                    currentInput = currentInput.Substring(0, currentInput.Length - 1);
                    if (isEditingRange) UpdateRangeSetupDisplay();
                }
            }
        }

        private void HandleNextStepButton()
        {
            if (currentState == AppState.Measurement)
            {
                pressureMeasurement.CycleUnits();
                displayManager.DisplayText(pressureMeasurement.GetDisplayText(), true, false);
                displayManager.UpdateStatus(pressureMeasurement.GetCurrentUnit());
            }
            else if (currentState == AppState.CalibrationProcess)
            {
                RecordCalibrationPoint();
            }
        }

        private void HandleFastButton()
        {
            if (currentState == AppState.CalibrationProcess) RecordCalibrationPoint();
        }
        #endregion

        #region Helper Methods
        private bool IsSetupState()
        {
            return currentState == AppState.SetupAverage || currentState == AppState.SetupPrecision ||
                   currentState == AppState.SetupTime || currentState == AppState.SetupDate;
        }

        private void GoBackToMenu()
        {
            currentState = AppState.MainMenu;
            menuSystem.GoBack();
            RenderMenu();
            displayManager.UpdateStatus("");
        }

        private void UpdateBatteryIndicator()
        {
            displayManager.UpdateBattery("100%");
        }

        public void EnterArchiveList()
        {
            currentState = AppState.ArchiveList;
            selectedArchiveIndex = 0;
            archiveScrollIndex = 0;
            RenderMenu();
        }

        public void EnterArchiveRecordView(MenuSystem.ArchiveRecord record)
        {
            currentState = AppState.ArchiveRecordView;
            currentRecord = record;
            RenderMenu();
        }

        public void EnterSetupAverage() { currentState = AppState.SetupAverage; tempInputString = menuSystem.GetSettings().averaging.ToString(); RenderMenu(); }
        public void EnterSetupPrecision() { currentState = AppState.SetupPrecision; tempInputString = menuSystem.GetSettings().precision.ToString(); RenderMenu(); }
        public void EnterSetupTime() { currentState = AppState.SetupTime; tempInputString = menuSystem.GetDeviceTime().ToString("HHmmss"); RenderMenu(); }
        public void EnterSetupDate() { currentState = AppState.SetupDate; tempInputString = menuSystem.GetDeviceTime().ToString("ddMMyyyy"); RenderMenu(); }
        public void EnterSetupContrast() { currentState = AppState.SetupContrast; RenderMenu(); }
        public void EnterInfoView() { currentState = AppState.InfoView; RenderMenu(); }

        public void ShowMessage(string msg, float duration)
        {
            currentState = AppState.TemporaryMessage;
            messageTimer = duration;
            displayManager.DisplayText(msg, false, false);
        }

        internal void StartPressureMeasurement()
        {
            currentState = AppState.Measurement;
            pressureMeasurement.StartMeasurement();
            displayManager.DisplayText("", true, false);
            displayManager.UpdateStatus("ИЗМЕРЕНИЕ");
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

        public void EnterRangeSetupMode()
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
            if (float.TryParse(currentInput.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value))
            {
                var calData = menuSystem.GetCalibrationData();
                if (editingUpperLimit)
                {
                    if (value <= calData.lowerLimit || float.IsNaN(value) || float.IsInfinity(value))
                    {
                        displayManager.UpdateStatus("Верхний предел должен быть больше нижнего");
                        return;
                    }
                    calData.upperLimit = value;
                    UpdateCalibrationPointsForNewRange(calData.lowerLimit, value);
                    currentState = AppState.Calibration;
                    isEditingRange = false;
                    RenderMenu();
                    displayManager.UpdateStatus("Пределы сохранены");
                }
                else
                {
                    calData.lowerLimit = value;
                    editingUpperLimit = true;
                    currentInput = calData.upperLimit.ToString("F1");
                    UpdateRangeSetupDisplay();
                }
            }
            else if (string.IsNullOrEmpty(currentInput))
            {
                editingUpperLimit = !editingUpperLimit;
                var calData = menuSystem.GetCalibrationData();
                currentInput = editingUpperLimit ? calData.upperLimit.ToString("F1") : calData.lowerLimit.ToString("F1");
                UpdateRangeSetupDisplay();
            }
        }

        private void UpdateCalibrationPointsForNewRange(float lower, float upper)
        {
            // Точки создаются только общим процессом начала поверки.
            menuSystem.GetCalibrationData().ResetCalibration();
        }

        private void StartCalibrationProcess()
        {
            if (!isPowerOn) return;
            menuSystem.StartCalibrationProcess();
            if (!menuSystem.GetCalibrationData().isCalibrationActive)
            {
                displayManager.UpdateStatus(menuSystem.LastCalibrationMessage);
                return;
            }
            currentState = AppState.CalibrationProcess;
            pressureMeasurement.StartMeasurement();
            UpdateCalibrationDisplay();
        }

        public void RecordLaboratoryPoint() => RecordCalibrationPoint();

        private void RecordCalibrationPoint()
        {
            var calData = menuSystem.GetCalibrationData();
            if (calData == null || !calData.isCalibrationActive || currentState != AppState.CalibrationProcess) return;
            if (pressureBridge != null) pressureBridge.SampleImmediately();
            if (pressureBridge == null || !pressureBridge.HasSample) { displayManager.UpdateStatus("Нет связи с эталоном"); return; }
            float refVal = pressureBridge.ReferencePressure;
            float testVal = pressureBridge.SensorPressure;
            var workbench = menuSystem.Workbench;
            if (workbench != null && !workbench.ValidatePumpMode())
            {
                displayManager.UpdateStatus("Проверьте режим помпы в журнале [J]"); return;
            }
            if (menuSystem.Laboratory != null && menuSystem.Laboratory.Definition.Mechanical &&
                (workbench == null || !workbench.TryManualReading(out testVal)))
            {
                displayManager.UpdateStatus("Введите показание стрелки в журнале [J]"); return;
            }
            menuSystem.SetCalibrationValue(refVal, testVal);
            if (menuSystem.LastSampleAccepted) workbench?.OnPointRecorded();
            UpdateCalibrationDisplay();
            displayManager.UpdateStatus(menuSystem.LastCalibrationMessage);
            if (!calData.isCalibrationActive)
            {
                currentState = AppState.Calibration;
                menuSystem.EnterResultsMode(); RenderMenu();
            }
        }
        #endregion

        #region Public API
        public void StartCalibration() => StartCalibrationProcess();
        public void StopCalibration()
        {
            menuSystem.Laboratory?.Cancel();
            currentState = isPowerOn ? AppState.Calibration : AppState.Off;
            menuSystem.GetCalibrationData().isCalibrationActive = false;
            pressureMeasurement.StopMeasurement();
        }
        public bool IsCalibrationActive() => menuSystem.GetCalibrationData()?.isCalibrationActive ?? false;
        public bool IsPowered => isPowerOn;
        public AppState GetCurrentState() => currentState;
        #endregion
        
        public void EmulatePt100(float resistance, float temp)
        {
            emulationData.emulatedValue = temp;
            emulationData.unit = "°C";
            ShowMessage($"Pt100: {resistance:F3} Ом = {temp:F2}°C", 2f);
            Debug.Log($"Эмуляция Pt100: {temp}°C");
        }

        public void EmulateThermocouple(string type, float temp)
        {
            emulationData.sensorType = type;
            emulationData.emulatedValue = temp;
            ShowMessage($"{type}: {temp:F1}°C", 2f);
        }

        public void EmulateAnalog(float min, float max, string unit)
        {
            emulationData.unit = unit;
            emulationData.emulatedValue = (min + max) / 2f;
            ShowMessage($"{min}-{max} {unit}", 2f);
        }
    }
}
