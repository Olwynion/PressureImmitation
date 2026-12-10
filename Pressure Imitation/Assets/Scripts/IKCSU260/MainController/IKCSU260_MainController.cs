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
        private bool _resumePressureVerification;
        private bool _resumeMeasurement;
        public bool IsInitialized { get; private set; }
        private bool _initializing;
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
            Off, MainMenu, Measurement, Calibration, RangeSetup, CalibrationProcess, PressureVerification,
            Editing, ArchiveList, ArchiveRecordView, InfoView, TemporaryMessage,
            SetupAverage, SetupPrecision, SetupTime, SetupDate, SetupContrast, ArchiveParameter, ProgramKey
        }
        #endregion

        #region Unity Lifecycle
        private void Start()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (IsInitialized || _initializing) return;
            _initializing = true;
            try { InitializeSystems(); SetupEventHandlers(); IsInitialized = true; }
            finally { _initializing = false; }
        }

        private void Update() => TickDevice();

        public void TickDevice()
        {
            if (!IsInitialized || _tickFrame == Time.frameCount) return;
            _tickFrame = Time.frameCount;
            TickDeviceFeatures(Time.unscaledDeltaTime);
            // ГЛАВНОЕ: Если выключено, ничего не обновляем!
            if (!isPowerOn) return;

            ValidateState();
            UpdateDeviceTime();
            UpdateMeasurementLogic();
            HandleTemporaryMessage();
            UpdateRealtimeDisplay();
            if (_periodicArchive) displayManager.UpdateStatus("Архив");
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
            inputHandler.OnSpecialButton += HandleProgram;
            inputHandler.OnAnyButton += () => { _idleSeconds = 0; };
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
            else if (currentState == AppState.CalibrationProcess || currentState == AppState.PressureVerification)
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
                    case AppState.ArchiveParameter:
                        RenderSetupInput(_parameterTitle, _parameterMinimum + "…" + _parameterMaximum, tempInputString);
                        break;
                    case AppState.ProgramKey:
                        displayManager.DisplayText("Программа\nЗадайте номер\nклавишами 1…6", false, false);
                        break;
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
                        displayManager.DisplayText("ИКСУ-260\nУчебная модель\nНКГЖ.408741.003РЭ2", false, false);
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
            string upper = editingUpperLimit ? "> " + currentInput : _draftUpper.ToString("0.###");
            string lower = !editingUpperLimit ? "> " + currentInput : _draftLower.ToString("0.###");
            string text = "Поверка ПД\nПоверяем. датчик\n" +
                "Верхний предел\n" + upper + " " + calData.testSensorUnit + "\n" +
                "Нижний предел\n" + lower + " " + calData.testSensorUnit;
            displayManager.DisplayText(text, false, false);
        }

        private void UpdateCalibrationDisplay()
        {
            var data = menuSystem.GetCalibrationData();
            bool mechanical = data.testSensorType == "Механический ПД";
            if (pressureBridge == null || !pressureBridge.HasSample)
            {
                displayManager.DisplayText("Поверка ПД\nНЕТ СВЯЗИ\nПроверьте ПДЭ", false, false);
                return;
            }
            string displayUnit = menuSystem.Laboratory != null ? menuSystem.Laboratory.Definition.Unit : data.refSensorUnit;
            float reference = Laboratory.LabDefinition.Convert(pressureMeasurement.CurrentPressure, "МПа", displayUnit);
            string format = "F" + menuSystem.GetSettings().precision;
            string text = (mechanical ? "Поверка МПД" : "Поверка ЭПД") + "\n" +
                "Pэт: " + reference.ToString(format) + " " + displayUnit;
            if (!mechanical)
            {
                float current = pressureMeasurement.CurrentCurrent;
                float measured = Laboratory.LabDefinition.PressureFromCurrent(current, data.lowerLimit, data.upperLimit, data.outputSignal);
                float actual = Laboratory.LabDefinition.Convert(pressureMeasurement.CurrentPressure, "МПа", data.testSensorUnit);
                float error = Mathf.Abs(actual - measured) / (data.upperLimit - data.lowerLimit) * 100f;
                text += "\nIизм: " + current.ToString(format) + " мА\nPизм: " + measured.ToString(format) +
                    " " + data.testSensorUnit + "\nПогр: " + error.ToString(format) + " %";
            }
            displayManager.DisplayText(text, false, false);
        }

        public void EnterPressureVerification()
        {
            if (displayManager == null || pressureMeasurement == null) return;
            _resumePressureVerification = true;
            _resumeMeasurement = false;
            currentState = AppState.PressureVerification;
            isEditingRange = false;
            pressureMeasurement?.StartMeasurement();
            var session = menuSystem.Laboratory;
            if (menuSystem.GetCalibrationData().isCalibrationActive && session != null &&
                (session.Phase == Laboratory.LabPhase.Forward || session.Phase == Laboratory.LabPhase.Hold || session.Phase == Laboratory.LabPhase.Backward))
                currentState = AppState.CalibrationProcess;
            // Учебная последовательность запускается отдельно от рабочего экрана прибора.
            if (menuSystem.Laboratory != null && menuSystem.Laboratory.Phase == Laboratory.LabPhase.Ready)
                StartCalibrationProcess();
            displayManager.UpdateStatus("");
            displayManager.SetIndicatorText("");
            UpdateCalibrationDisplay();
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
            if (isPowerOn && menuSystem.Workbench != null && !menuSystem.Laboratory.CanFinish &&
                menuSystem.Laboratory.Phase != Laboratory.LabPhase.Preparation && !_confirmedPowerOff)
            {
                menuSystem.Workbench.AskDecision("Выключить ИКСУ и прервать текущий цикл? Записанные точки сохранятся; измерения потребуется повторить.",
                    () => { _confirmedPowerOff = true; TogglePower(); _confirmedPowerOff = false; menuSystem.Workbench.SetJournalOpen(false); });
                return;
            }
            _periodicArchive = false;
            _idleSeconds = 0;
            menuSystem.SaveDeviceState();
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
                if (_resumePressureVerification && menuSystem.PressureVerificationConfigured)
                    EnterPressureVerification();
                else if (_resumeMeasurement) StartPressureMeasurement();
            }
            else
            {
                currentState = AppState.Off;
                if (menuSystem.Laboratory != null && menuSystem.Laboratory.Phase != Laboratory.LabPhase.Preparation)
                    menuSystem.Laboratory.Cancel("ИКСУ выключен до завершения измерений");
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
            if (currentState == AppState.Measurement || currentState == AppState.CalibrationProcess || currentState == AppState.PressureVerification)
            {
                TriggerArchive();
                if (currentState == AppState.Measurement) return;
            }
            if (currentState == AppState.CalibrationProcess || currentState == AppState.PressureVerification)
            {
                if (!menuSystem.GetCalibrationData().isCalibrationActive) StartCalibrationProcess();
                RecordCalibrationPoint();
                return;
            }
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
            if (currentState == AppState.ArchiveParameter)
            {
                int.TryParse(tempInputString, out int value);
                tempInputString = Mathf.Clamp(value + (up ? -1 : 1), _parameterMinimum, _parameterMaximum).ToString(); RenderMenu();
            }
            else if (currentState == AppState.ArchiveList)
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
                if (!SaveDraftRangeField()) return;
                editingUpperLimit = !editingUpperLimit;
                currentInput = (editingUpperLimit ? _draftUpper : _draftLower).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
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
            if (ApplyArchiveParameter()) return;
            if (currentState == AppState.SetupContrast) menuSystem.SaveDeviceState();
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
                    if (currentState == AppState.SetupTime) displayManager.UpdateStatus("Неверное время ЧЧММСС");
                    break;
                case AppState.SetupDate:
                    TryApplyDateInput();
                    if (currentState == AppState.SetupDate) displayManager.UpdateStatus("Неверная дата ДДММГГГГ");
                    break;
                case AppState.SetupContrast:
                case AppState.InfoView:
                    GoBackToMenu();
                    break;
                case AppState.RangeSetup:
                    HandleRangeSetupEnter();
                    break;
                case AppState.PressureVerification:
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
            int max = currentState == AppState.SetupAverage ? 100 : 4;
            int min = currentState == AppState.SetupAverage ? 1 : 0;
            if (!int.TryParse(tempInputString, out int value) || value < min || value > max) { displayManager.UpdateStatus("Допустимо " + min + "…" + max); return; }
            int minimum = currentState == AppState.SetupAverage ? 1 : 0;
            int maximum = currentState == AppState.SetupAverage ? 100 : 4;
            if (!int.TryParse(tempInputString, out int candidate) || candidate < minimum || candidate > maximum)
            { displayManager.UpdateStatus("Допустимо " + minimum + "…" + maximum); return; }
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
            _periodicArchive = false;
            if (currentState == AppState.ArchiveParameter) { currentState = AppState.MainMenu; RenderMenu(); return; }
            if (currentState == AppState.ProgramKey) { currentState = _programReturn; RenderWorkingMode(); return; }
            if (currentState == AppState.SetupContrast) { menuSystem.GetSettings().contrast = _contrastOriginal; displayManager.SetDisplayContrast(_contrastOriginal); }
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
                    currentState = AppState.MainMenu;
                    isEditingRange = false;
                    RenderMenu();
                    break;
                case AppState.PressureVerification:
                case AppState.CalibrationProcess:
                    currentState = AppState.MainMenu;
                    menuSystem.ResetToMainMenu();
                    isEditingRange = false;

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
            if (HandleFeatureDigit(digit)) return;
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
            else if (currentState == AppState.RangeSetup)
            {
                EditFixedPoint(digit, false);
                UpdateRangeSetupDisplay();
            }
            else if (currentState == AppState.Editing)
            {
                currentInput += digit.ToString();
                if (currentState == AppState.RangeSetup) UpdateRangeSetupDisplay();
            }
        }

        private void HandleMinusButton()
        {
            if (currentState == AppState.ArchiveParameter && _parameterMinimum < 0) { tempInputString = tempInputString.StartsWith("-") ? tempInputString.Substring(1) : "-" + tempInputString; RenderMenu(); return; }
            if (currentState != AppState.RangeSetup && currentState != AppState.Editing) return;
            currentInput = currentInput.StartsWith("-") ? currentInput.Substring(1) : "-" + currentInput;
            if (currentState == AppState.RangeSetup) UpdateRangeSetupDisplay();
        }

        private void HandleShiftButton()
        {
            if (currentState == AppState.RangeSetup)
            {
                EditFixedPoint(0, true);
                UpdateRangeSetupDisplay();
                return;
            }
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

        private void EditFixedPoint(int digit, bool erase)
        {
            int precision = menuSystem.GetSettings().precision;
            decimal scale = (decimal)Mathf.Pow(10, precision);
            if (!decimal.TryParse(currentInput.Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out decimal value)) value = 0;
            bool negative = currentInput.StartsWith("-");
            decimal units = decimal.Round(Math.Abs(value) * scale);
            units = erase ? decimal.Floor(units / 10m) : units * 10m + digit;
            if (units > 999999999m) return;
            currentInput = (negative ? "-" : "") + (units / scale).ToString("F" + precision, System.Globalization.CultureInfo.InvariantCulture);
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
            // FAST/SLOW относится к скорости воспроизведения; запись измерений выполняется REC.
        }
        #endregion

        #region Helper Methods
        private bool IsSetupState()
        {
            return currentState == AppState.SetupAverage || currentState == AppState.SetupPrecision ||
                   currentState == AppState.SetupTime || currentState == AppState.SetupDate || currentState == AppState.ArchiveParameter;
        }

        private void GoBackToMenu()
        {
            menuSystem.SaveDeviceState();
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
        public void EnterSetupContrast() { _contrastOriginal = menuSystem.GetSettings().contrast; currentState = AppState.SetupContrast; RenderMenu(); }
        public void EnterInfoView() { currentState = AppState.InfoView; RenderMenu(); }

        public void ShowMessage(string msg, float duration)
        {
            currentState = AppState.TemporaryMessage;
            messageTimer = duration;
            displayManager.DisplayText(msg, false, false);
        }

        internal void StartPressureMeasurement()
        {
            _resumeMeasurement = true; _resumePressureVerification = false;
            currentState = AppState.Measurement;
            pressureMeasurement.StartMeasurement();
            displayManager.DisplayText(pressureMeasurement.GetDisplayText(), true, false);
            displayManager.SetIndicatorText("");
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

        private float _draftUpper, _draftLower;

        public void EnterRangeSetupMode()
        {
            if (menuSystem == null || displayManager == null) return;
            currentState = AppState.RangeSetup;
            isEditingRange = true;
            editingUpperLimit = true;
            _draftUpper = menuSystem.GetCalibrationData().upperLimit;
            _draftLower = menuSystem.GetCalibrationData().lowerLimit;
            currentInput = _draftUpper.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            UpdateRangeSetupDisplay();
            displayManager.UpdateStatus("Ввод пределов");
        }

        private bool SaveDraftRangeField()
        {
            if (!float.TryParse(currentInput.Replace(',', '.'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float value) || !Laboratory.LabDefinition.Finite(value))
            {
                displayManager.UpdateStatus("Неверное число"); return false;
            }
            if (editingUpperLimit) _draftUpper = value; else _draftLower = value;
            return true;
        }

        private void HandleRangeSetupEnter()
        {
            if (!SaveDraftRangeField()) return;
            if (_draftUpper <= _draftLower)
            {
                displayManager.UpdateStatus("Значение выходит за пределы допустимого!"); return;
            }
            var data = menuSystem.GetCalibrationData();
            data.upperLimit = _draftUpper; data.lowerLimit = _draftLower;
            UpdateCalibrationPointsForNewRange(_draftLower, _draftUpper);
            isEditingRange = false;
            menuSystem.CompletePressureSetup();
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
                displayManager.UpdateStatus("Введите отсчёт: панель [F4]"); return;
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
        public void RestoreDevice(bool powered, int mode)
        {
            _resumePressureVerification = mode == (int)AppState.CalibrationProcess || mode == (int)AppState.PressureVerification;
            _resumeMeasurement = mode == (int)AppState.Measurement;
            _confirmedPowerOff = true;
            if (powered != isPowerOn) TogglePower();
            _confirmedPowerOff = false;
            if (powered && _resumePressureVerification) EnterPressureVerification();
            else if (powered && _resumeMeasurement) StartPressureMeasurement();
        }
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
        #region Additional device functions

        private int _tickFrame = -1, _contrastOriginal;
        private bool _confirmedPowerOff, _periodicArchive;
        private float _idleSeconds, _archiveElapsed;
        private string _parameterTitle;
        private int _parameterMinimum, _parameterMaximum;
        private Action<int> _parameterApply;
        private AppState _programReturn;
        public bool IsArchiveRecording => _periodicArchive;

        private void TickDeviceFeatures(float seconds)
        {
            if (!isPowerOn) return;
            inputHandler.SetSound(menuSystem.GetSettings().soundEnabled);
            _idleSeconds += seconds;
            if (menuSystem.GetSettings().autoOff && _idleSeconds >= 900)
            {
                // Автовыключение является свойством прибора, а не действием студента.
                _confirmedPowerOff = true; TogglePower(); _confirmedPowerOff = false;
                return;
            }
            if (!_periodicArchive) return;
            _archiveElapsed += seconds;
            int period = menuSystem.GetSettings().archivePeriod;
            if (period <= 0 || menuSystem.GetArchiveRecords().Count >= 1000) { _periodicArchive = false; return; }
            if (_archiveElapsed >= period) { _archiveElapsed %= period; ArchiveFrame(); }
        }

        private void TriggerArchive()
        {
            if (menuSystem.GetSettings().archivePeriod == 0) ArchiveFrame();
            else
            {
                _periodicArchive = !_periodicArchive;
                _archiveElapsed = 0;
                if (_periodicArchive) ArchiveFrame();
                displayManager.UpdateStatus(_periodicArchive ? "Архив" : "Архивация остановлена");
            }
        }

        private void ArchiveFrame()
        {
            if (pressureBridge != null) pressureBridge.SampleImmediately();
            string value = pressureMeasurement.GetDisplayText();
            var data = menuSystem.GetCalibrationData();
            if (currentState != AppState.Measurement)
            {
                string displayUnit = menuSystem.Laboratory != null ? menuSystem.Laboratory.Definition.Unit : data.refSensorUnit;
                float reference = pressureMeasurement.ConvertPressure(pressureMeasurement.CurrentPressure, pressureMeasurement.BaseUnit, displayUnit);
                value = "Рэт: " + reference.ToString("F" + menuSystem.GetSettings().precision) + " " + displayUnit +
                    (pressureBridge == null ? "" : "\nI: " + pressureBridge.CurrentCurrent.ToString("F3") + " мА");
            }
            menuSystem.AddToArchive("Кадр измерений", value.Replace('\n', ' '), value);
            displayManager.FlashDisplay(.15f);
        }

        public void EnterArchiveParameter(string title, int value, int minimum, int maximum, Action<int> apply)
        {
            _parameterTitle = title; _parameterMinimum = minimum; _parameterMaximum = maximum; _parameterApply = apply;
            tempInputString = value.ToString(); currentState = AppState.ArchiveParameter; RenderMenu();
        }

        private bool ApplyArchiveParameter()
        {
            if (currentState != AppState.ArchiveParameter) return false;
            if (!int.TryParse(tempInputString, out int value) || value < _parameterMinimum || value > _parameterMaximum)
            { displayManager.UpdateStatus("Вне допустимого диапазона"); return true; }
            _parameterApply(value); menuSystem.SaveDeviceState(); currentState = AppState.MainMenu; RenderMenu(); return true;
        }

        private void HandleProgram()
        {
            if (currentState == AppState.Measurement || currentState == AppState.CalibrationProcess || currentState == AppState.PressureVerification)
            {
                _programReturn = currentState; currentState = AppState.ProgramKey; RenderMenu();
            }
            else if (currentState == AppState.ArchiveParameter) { tempInputString = "0"; RenderMenu(); }
            else if (currentState == AppState.SetupAverage) { tempInputString = "10"; RenderMenu(); }
            else if (currentState == AppState.SetupPrecision) { tempInputString = "3"; RenderMenu(); }
        }

        private bool HandleFeatureDigit(int digit)
        {
            if (currentState == AppState.ProgramKey)
            {
                if (digit >= 1 && digit <= 6)
                {
                    menuSystem.AssignHotkey(digit, _programReturn == AppState.Measurement, pressureMeasurement.GetCurrentUnit());
                    currentState = _programReturn; RenderWorkingMode();
                }
                return true;
            }
            if (currentState == AppState.MainMenu && menuSystem.CurrentNode?.id == "root" && digit >= 1 && digit <= 6)
                return menuSystem.InvokeHotkey(digit);
            return false;
        }

        public string MeasurementUnit => pressureMeasurement.GetCurrentUnit();

        public void RestoreMeasurementUnit(string unit) { if (!string.IsNullOrEmpty(unit)) pressureMeasurement.SetUnit(unit); }

        private void OnApplicationQuit() { if (menuSystem != null) menuSystem.SaveDeviceState(); }

        private void RenderWorkingMode()
        {
            if (currentState == AppState.Measurement) displayManager.DisplayText(pressureMeasurement.GetDisplayText(), true, false);
            else UpdateCalibrationDisplay();
        }
        #endregion

    }
}
