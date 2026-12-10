namespace Laboratory
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using IKCSU260.MainController;
    using IKCSU260.Menu;
    using TMPro;
    using UnityEngine;
    using UnityEngine.EventSystems;
    using UnityEngine.UI;

    [DefaultExecutionOrder(900)]
    public sealed partial class LabWorkbench : MonoBehaviour
    {
        private MenuSystem _menu;
        private MainController _main;
        private ThreeD.InstrumentInspection _inspection;
        private PressureController _pressure;
        private ThreeD.AnalogGaugeVisual _gauge;
        private ThreeD.PressureReadout[] _readouts;
        private Transform _signalCable, _hose;
        private LabConnectionVisuals _connections;
        public LabValveBank Valves { get; private set; }
        public LabConnectionPorts Ports { get; private set; }
        public TMP_FontAsset InterfaceFont => _font;
        public bool CanDisconnectPressureLine => Mathf.Abs(_pressure.GetPressureInMPa()) <= LabSession.DepressurizedToleranceMpa &&
            Mathf.Abs(Valves.SelectedPressure) <= LabSession.DepressurizedToleranceMpa;
        public bool IsIksuPowered => _main != null && _main.IsPowered;
        public string CompletionNotice => _notice;
        public string LearningNextAction { get; private set; } = "";
        private LabCompletionPanel _completion;
        private RectTransform _completionButton;
        private Pressure.PressureDataBridge _bridge;
        private Canvas _canvas;
        private RectTransform _panel;
        private GameObject _sheet;
        private TextMeshProUGUI _hud, _description, _feedback, _heading;
        private TextMeshProUGUI _learningText;
        private GameObject _learningCard;
        private LabMode? _requestedMode;
        private GameObject _modePrompt;
        private RectTransform _scrollRect;
        private Button _close;
        private readonly List<Button> _labButtons = new List<Button>();
        private readonly List<Button> _faultButtons = new List<Button>();
        private readonly List<Button> _modeButtons = new List<Button>();
        public bool IsInspectingInstrument => _inspection != null && _inspection.IsInspecting;
        public bool IsAssessment => Session.Mode == LabMode.Assessment;
        private Vector2 _layoutSize;
        private TMP_InputField _manual;
        private readonly List<Button> _controls = new List<Button>();
        private readonly List<Behaviour> _suspended = new List<Behaviour>();
        private TMP_FontAsset _font;
        private CursorLockMode _previousLock;
        private bool _previousCursor;
        private float _refresh;
        private string _notice = "";
        private bool _pneumatic, _reference, _signal, _polarity = true, _valve;
        private bool _sensorBackward;
        public LabSession Session => _menu.Laboratory;
        public bool IsJournalOpen => _sheet != null && _sheet.activeSelf;
        public bool SensorConnected => _pneumatic && Valves.SelectedOpen;
        public float ManualReading { get; private set; }
        public bool HasManualReading { get; private set; }

        public static LabWorkbench Ensure(MenuSystem menu)
        {
            var workbench = menu.Workbench;
            if (workbench == null) workbench = new GameObject("Laboratory session").AddComponent<LabWorkbench>();
            workbench.Initialize(menu);
            return workbench;
        }

        public void Initialize(MenuSystem menu)
        {
            if (_menu != null) return;
            _menu = menu;
            menu.AttachWorkbench(this);
            _main = FindObjectOfType<MainController>(true);
            _inspection = FindObjectOfType<ThreeD.InstrumentInspection>(true);
            _pressure = FindObjectOfType<PressureController>();
            _gauge = FindObjectOfType<ThreeD.AnalogGaugeVisual>();
            _readouts = FindObjectsOfType<ThreeD.PressureReadout>();
            foreach (var connection in FindObjectsOfType<ThreeD.FlexibleConnection>())
            {
                if (connection.name == "PD4 to IKSU signal cable") _signalCable = connection.transform;
                if (connection.name == "Pump to collector pressure hose") _hose = connection.transform;
            }
            foreach (var text in FindObjectsOfType<TMP_Text>(true))
                if (text.font != null) { _font = text.font; break; }
            if (_font == null) _font = TMP_Settings.defaultFontAsset;
            var bridge = FindObjectOfType<Pressure.PressureDataBridge>(true);
            _bridge = bridge;
            if (bridge != null) bridge.BindLaboratory(this, menu);
            if (_gauge != null) _gauge.BindLaboratory(this);
            foreach (var readout in _readouts) readout.BindLaboratory(this);
            _connections = gameObject.AddComponent<LabConnectionVisuals>();
            _connections.Initialize(_signalCable, _readouts);
            Valves = gameObject.AddComponent<LabValveBank>();
            Valves.InitializeScene();
            _pressure.BindLaboratory(this);
            BuildUi();
            Select(LabKind.Pressure76);
            Ports = _connections.InstallPorts(this, _hose == null ? null : _hose.GetComponent<ThreeD.FlexibleConnection>());
            if (_gauge != null) _gauge.gameObject.AddComponent<ThreeD.GaugeDialReadability>();
            _main.EnsureInitialized();
            InitializePersistence();
        }

        public void Select(LabKind kind)
        {
            if (_menu == null) return;
            if (Session != null && ((Session.Phase != LabPhase.Preparation && !Session.ShutdownCompleted) || !CanDisconnectPressureLine))
            {
                _notice = "Сначала завершите текущую работу: сброс давления, проверка нуля и отключение. Для прерывания используйте «Новый цикл»";
                return;
            }
            bool endingValveInteraction = Valves.Count > 0 && Valves.SelectedIndex != LabValveBank.BranchFor(kind) &&
                Valves.Branch(Valves.SelectedIndex) != null && Valves.Branch(Valves.SelectedIndex).IsActive;
            var mode = Session != null ? Session.Mode : LabMode.Learning;
            _menu.SelectLaboratory(kind, false);
            Session.SetMode(mode);
            if (mode == LabMode.Assessment) Session.SetFault((LabFault)UnityEngine.Random.Range(0, 4));
            if (_completion != null) { _completion.CopyStudent(); _completion.ResetForSession(); }
            if (Ports != null) Ports.ResetSelection();
            foreach (var readout in _readouts) readout.RefreshLaboratoryLabels();
            _pneumatic = _reference = _signal = _valve = false; _polarity = true;
            _sensorBackward = false;
            HasManualReading = false;
            if (_manual != null) _manual.SetTextWithoutNotify("");
            ClearQuickReading();
            _pressure.ConfigureLaboratory(kind == LabKind.Vacuum77);
            Valves.ResetPressure();
            Valves.SelectBranch(LabValveBank.BranchFor(kind));
            ApplyConnections();
            if (endingValveInteraction)
            {
                var interaction = FindObjectOfType<InteractionSystem>(true);
                bool otherAction = interaction != null && interaction.IsActionActive();
                _previousLock = otherAction ? CursorLockMode.None : CursorLockMode.Locked;
                _previousCursor = otherAction;
                if (!IsJournalOpen) { Cursor.lockState = _previousLock; Cursor.visible = _previousCursor; }
            }
            if (IsJournalOpen) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            _notice = "Выбрана работа " + Session.Definition.Number + ". Остальные ветви закрыты автоматически. Журнал [J]";
            RefreshUi();
        }

        private void Update()
        {
            if (_menu == null || Session == null) return;
            TickPersistence();
            TickGuidedUi();
            _main.TickDevice();
            TickManometerUi();
            if (LabTestControls.Enabled && Time.timeScale > 0f && (_manual == null || !_manual.isFocused) && !ReadingEntryActive &&
                (_completion == null || !_completion.IsEditing) &&
                (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                if (Input.GetKeyDown(KeyCode.P)) SetTestPressure();
                if (Input.GetKeyDown(KeyCode.H)) SkipTestHold();
                if (Input.GetKeyDown(KeyCode.End)) SkipToCompletion();
            }
            if (Time.timeScale > 0f && Input.GetKeyDown(KeyCode.J) && (_manual == null || !_manual.isFocused) && !ReadingEntryActive && (_completion == null || !_completion.IsEditing)) SetJournalOpen(!IsJournalOpen);
            if (IsJournalOpen && Input.GetKeyDown(KeyCode.Escape)) SetJournalOpen(false);
            if (Time.timeScale > 0f)
            {
                Valves.Observe(_pneumatic ? _pressure.GetPressureInMPa() : 0f);
                if (_valve != Valves.SelectedOpen)
                {
                    _valve = Valves.SelectedOpen;
                    ApplyConnections(false);
                }
                float p = LabDefinition.Convert(_pressure.GetPressureInMPa(), "МПа", Session.Definition.Unit);
                Session.Observe(p, Time.deltaTime, LabDefinition.Convert(_pressure.PassivePressureChangeMpa, "МПа", Session.Definition.Unit));
                Session.ObserveShutdownPressure(_pressure.GetPressureInMPa(), Valves.SelectedPressure);
                if (Session.Phase == LabPhase.Preparation || Session.Phase == LabPhase.Cancelled)
                    _menu.GetCalibrationData().isCalibrationActive = false;
            }
            _refresh -= Time.unscaledDeltaTime;
            if (_refresh <= 0) { _refresh = 0.15f; RefreshUi(); }
        }

        public bool SetTestPressure()
        {
            if (!LabTestControls.Enabled || !LabTestControls.TryGetPressure(Session, out float target)) return false;
            if (_pressure.ReliefValve != null) _pressure.ReliefValve.SetClosureDegree(1f);
            _pressure.SetVacuumMode(target < 0f);
            _pressure.SetPressureDirectly(target * 1000f);
            Session.LogAction("Тестовая установка давления: " + target.ToString("0.######", CultureInfo.InvariantCulture) + " МПа");
            return true;
        }

        public bool SkipTestHold()
        {
            if (!LabTestControls.Enabled || Session.Phase != LabPhase.Hold || !Session.ConnectionsReady) return false;
            if (!SetTestPressure()) return false;
            Valves.Observe(_pressure.GetPressureInMPa());
            Session.Observe(Session.Definition.HoldPressure,
                (Session.Definition.HoldSeconds - Session.HoldElapsed + .001f) / Session.TimeScale);
            Session.LogAction("Тестовый пропуск непрерывной выдержки 5 минут");
            RefreshUi();
            return Session.Phase == LabPhase.Backward;
        }

        public bool SkipToCompletion()
        {
            if (!LabTestControls.SkipToCompletion(Session)) return false;
            _main.StopCalibration();
            if (Ports != null) Ports.ResetSelection();
            _notice = "Переход к завершению: сбросьте давление, проверьте ноль и отключите приборы";
            SaveProgress();
            RefreshUi();
            return true;
        }

        public float SensorReadingMpa(float physicalMpa)
        {
            Valves.Observe(_pneumatic ? physicalMpa : 0f);
            physicalMpa = Valves.SelectedPressure;
            var definition = Session.Definition;
            float value = LabDefinition.Convert(physicalMpa, "МПа", definition.Unit);
            // Фиксированная характеристика и гистерезис позволяют повторить учебный эксперимент.
            // Закрытие вентиля прерывает поверку, но не меняет состояние запертого датчика.
            if (Valves.SelectedOpen) CaptureSensorDirection();
            float reading = LabFaultModel.Reading(definition, Session.Fault, value, _sensorBackward, Time.time);
            return LabDefinition.Convert(reading, definition.Unit, "МПа");
        }

        public bool TryManualReading(out float reading)
        {
            reading = ManualReading;
            if (!HasManualReading) { Session.RegisterRejectedAction(); _notice = "Считайте манометр и введите отсчёт на панели справа [F4]"; FocusManometerReading(); return false; }
            return true;
        }

        public bool SelectFault(LabFault fault)
        {
            if (IsAssessment) { _notice = "В проверке состояние датчика определяют по измерениям"; return false; }
            if (!Session.SetFault(fault)) return false;
            _sensorBackward = false;
            HasManualReading = false;
            if (_manual != null) _manual.SetTextWithoutNotify("");
            ClearQuickReading();
            _notice = LabFaultModel.Description(fault);
            RefreshUi();
            return true;
        }

        public bool SelectMode(LabMode mode)
        {
            if (Session.Mode == mode) { _requestedMode = null; _modePrompt.SetActive(false); return true; }
            if ((Session.Phase != LabPhase.Preparation && !Session.ShutdownCompleted) || !CanDisconnectPressureLine)
            {
                _requestedMode = mode;
                SetJournalOpen(true);
                _modePrompt.SetActive(true);
                _modePrompt.transform.SetAsLastSibling();
                return false;
            }
            var fault = Session.Fault;
            if (Session.ShutdownCompleted) NewCycle();
            Session.SetMode(mode);
            Select(Session.Definition.Kind);
            Session.SetFault(mode == LabMode.Assessment ? (LabFault)UnityEngine.Random.Range(0, 4) : fault);
            _requestedMode = null;
            _modePrompt.SetActive(false);
            RefreshUi();
            return true;
        }

        private void ConfirmModeChange()
        {
            _modePrompt.SetActive(false);
            if (!Session.CanFinish) { _main.StopCalibration(); SaveProtocol(); }
            _notice = "Выбран режим «" + LabGuidance.ModeTitle(_requestedMode.Value) +
                "». Завершите отключение и нажмите «Завершить работу»: новый режим начнётся после сохранения протокола.";
            _completion.Open();
        }

        private void CaptureSensorDirection()
        {
            // Завершение или прерывание процедуры само по себе не меняет гистерезис прибора.
            if (Session.Phase == LabPhase.Backward) _sensorBackward = true;
            else if (Session.Phase == LabPhase.Forward) _sensorBackward = false;
        }

        public bool ValidatePumpMode()
        {
            if (Session.Definition.Kind != LabKind.Vacuum77 || Mathf.Abs(Session.Target) < 0.001f) return true;
            if (_pressure.VacuumMode == (Session.Target < 0f)) return true;
            Session.RegisterRejectedAction();
            if (IsAssessment) { _notice = "Режим помпы не соответствует контрольной точке"; return false; }
            _notice = Session.Target < 0f ? "Переключите помпу в режим вакуума" : "Переключите помпу в режим давления";
            return false;
        }

        public void OnPointRecorded()
        {
            HasManualReading = false;
            if (_manual != null) _manual.SetTextWithoutNotify("");
            ClearQuickReading();
            _notice = "";
            if (Session.Complete)
            {
                SaveProtocol();
                _notice = "Измерения сохранены. Выполните безопасное завершение по подсказке на стенде.";
            }
            RefreshUi();
        }

        public void ConfigureConnections(bool pneumatic, bool reference, bool signal, bool polarity, bool valve, bool fromPort = false)
        {
            if (IsAssessment && !fromPort)
            {
                Session.RegisterRejectedAction();
                _notice = "В режиме проверки соберите схему через разъёмы на стенде";
                return;
            }
            if (_pneumatic && !pneumatic && !CanDisconnectPressureLine)
            {
                _notice = "Перед отключением шланга сбросьте давление в коллекторе и выбранном приборе";
                return;
            }
            _pneumatic = pneumatic; _reference = reference; _signal = signal && !Session.Definition.Mechanical; _polarity = polarity; _valve = valve;
            ApplyConnections();
        }

        private void ApplyConnections(bool setValve = true)
        {
            if (Session.ValveOpen) CaptureSensorDirection();
            if (setValve)
            {
                Valves.Observe(_pneumatic ? _pressure.GetPressureInMPa() : 0f);
                Valves.SetSelectedOpen(_valve);
            }
            Session.SetConnections(_pneumatic, _reference, _signal, _polarity, _valve);
            if (_hose != null) _hose.gameObject.SetActive(_pneumatic);
            if (_signalCable != null) _signalCable.gameObject.SetActive(_signal && !Session.Definition.Mechanical);
            _connections.Apply(Session);
            if (Ports != null) Ports.Refresh();
            _notice = "";
        }

        private void Prepare()
        {
            _notice = "";
            Session.Prepare();
        }

        public void BeginCalibration()
        {
            if (IsAssessment)
            {
                _notice = "Начните поверку кнопками ИКСУ";
                return;
            }
            if (!_main.IsPowered)
            {
                _notice = "Включите ИКСУ-260 кнопкой ON/OFF"; return;
            }
            _notice = "";
            _main.StartCalibration();
        }

        private void NewCycle()
        {
            if (Session.Phase != LabPhase.Preparation && !Session.CanFinish && !Session.ShutdownCompleted)
            {
                AskDecision("Прервать текущий цикл? Записанные точки останутся в протоколе. Перед новым циклом потребуется безопасно отключить оборудование.", () => { Session.Cancel("Студент подтвердил новый цикл"); NewCycle(); });
                return;
            }
            if (Session.Phase != LabPhase.Preparation && !Session.ShutdownCompleted)
            {
                _main.StopCalibration();
                SaveProtocol();
                _notice = "Завершите безопасное отключение перед новым циклом";
                _completion.Open();
                return;
            }
            if (!CanDisconnectPressureLine)
            {
                _notice = "Перед новым циклом сбросьте давление в коллекторе и приборе";
                return;
            }
            if (Session.Phase != LabPhase.Preparation)
            {
                Session.Cancel();
                SaveProtocol();
            }
            _main.StopCalibration();
            if (Ports != null) Ports.ResetSelection();
            var kind = Session.Definition.Kind;
            var fault = Session.Fault;
            var mode = Session.Mode;
            _menu.SelectLaboratory(kind, false);
            Session.SetMode(mode);
            Session.SetFault(mode == LabMode.Assessment ? (LabFault)UnityEngine.Random.Range(0, 4) : fault);
            if (_completion != null) { _completion.CopyStudent(); _completion.ResetForSession(); }
            _pressure.ResetPressure();
            Valves.ResetPressure();
            _pneumatic = _reference = _signal = _valve = false;
            _sensorBackward = false;
            ApplyConnections(); HasManualReading = false;
            if (_manual != null) _manual.SetTextWithoutNotify("");
            ClearQuickReading();
            _notice = "Новый цикл. Подготовьте схему";
        }

        public string SaveProtocol()
        {
            try
            {
                string directory = ProtocolOutputDirectory;
                Directory.CreateDirectory(directory);
                string name = "Lab_" + Session.Definition.Number.Replace('.', '_') + "_" + Session.StartedUtc.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                string path = Path.Combine(directory, name + ".csv");
                File.WriteAllText(path, Session.ExportCsv(), new System.Text.UTF8Encoding(true));
                File.WriteAllText(Path.ChangeExtension(path, ".html"), LabProtocolPrint.Render(Session), new System.Text.UTF8Encoding(false));
                _notice = "Протокол сохранён: CSV и печатная форма\n" + name;
                Debug.Log("Протокол лабораторной: " + path);
                return path;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _notice = "Не удалось сохранить протокол: " + ex.Message;
                return null;
            }
        }

        public bool CheckFinalZero(string manualReading = "")
        {
            float pressure = _pressure.GetPressureInMPa();
            Valves.Observe(_pneumatic ? pressure : 0);
            float reading;
            if (Session.Definition.Mechanical)
            {
                if (!float.TryParse(manualReading.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out reading))
                {
                    _notice = "Введите показание стрелки при нулевом давлении";
                    return false;
                }
            }
            else
            {
                _bridge.SampleImmediately();
                reading = _bridge.SensorPressure;
            }
            bool accepted = Session.CheckFinalZero(pressure, Valves.SelectedPressure, reading, IsIksuPowered);
            if (accepted) { _notice = "Результат проверки нуля сохранён"; SaveProtocol(); }
            RefreshUi();
            return accepted;
        }

        public bool FinishWork()
        {
            if (Session.ShutdownCompleted) return true;
            _completion.CopyStudent();
            if (Session.Complete && string.IsNullOrEmpty(Session.StudentConclusion)) { _notice = "Выберите собственное заключение по прибору: ГОДЕН или НЕ ГОДЕН"; RefreshUi(); return false; }
            if (!Session.FinishShutdown(_pressure.GetPressureInMPa(), Valves.SelectedPressure, IsIksuPowered))
            {
                RefreshUi(); return false;
            }
            _menu.AddToArchive("ЛР " + Session.Definition.Number, Session.Verdict,
                "ЛР " + Session.Definition.Number + "\n" + Session.Verdict + "\n" + (Session.WorkCompleted ? "Работа завершена" : "Цикл прерван") +
                "\nПогр: " + Session.MaximumGamma.ToString("0.###") + "%\nВар: " + Session.MaximumVariation.ToString("0.###") + "%\nПротокол: журнал [J]");
            SaveProtocol(); RefreshUi();
            if (_requestedMode.HasValue) SelectMode(_requestedMode.Value);
            return true;
        }

        public string SavePrintableProtocol(bool open = true)
        {
            _completion.CopyStudent();
            string csv = SaveProtocol();
            if (csv == null) return null;
            string path = Path.ChangeExtension(csv, ".html");
            if (open) Application.OpenURL(new Uri(path).AbsoluteUri);
            return path;
        }

        public void OpenCompletion() => _completion.Open();

        public void SetJournalOpen(bool open)
        {
            if (open) EndManometerEntry();
            if (IsJournalOpen == open) return;
            _sheet.SetActive(open);
            if (open)
            {
                _previousLock = Cursor.lockState; _previousCursor = Cursor.visible;
                foreach (var behaviour in FindObjectsOfType<MonoBehaviour>())
                {
                    if (behaviour is PlayerController || behaviour is FirstPersonCameraController ||
                        behaviour is InteractionSystem || behaviour is IKSU_UI_Controller || behaviour is PauseMenu || behaviour is PumpController || behaviour is ValveController || behaviour is ThreeD.PumpReliefControl)
                    {
                        if (behaviour.enabled) { _suspended.Add(behaviour); behaviour.enabled = false; }
                    }
                }
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                RefreshUi();
            }
            else
            {
                foreach (var behaviour in _suspended) if (behaviour != null) behaviour.enabled = true;
                _suspended.Clear();
                Cursor.lockState = _previousLock; Cursor.visible = _previousCursor;
                RefreshUi();
            }
        }

        private void OnDestroy()
        {
            EndManometerEntry();
            foreach (var behaviour in _suspended) if (behaviour != null) behaviour.enabled = true;
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        private void RefreshUi()
        {
            if (Session == null || _hud == null) return;
            var d = Session.Definition;
            string phase = PhaseText();
            RefreshStatusPanel();
            _learningCard.SetActive((Session.Mode == LabMode.Learning || Session.CanFinish) && Time.timeScale > 0f && !IsJournalOpen && !IsInspectingInstrument);
            string next = LabGuidance.Live(Session, _menu.GetCalibrationData(), _main.IsPowered,
                _pressure.GetPressureInMPa(), Valves.SelectedPressure, HasManualReading);
            if (!IsAssessment && !Session.DirectionViolated &&
                (Session.Phase == LabPhase.Forward || Session.Phase == LabPhase.Backward) &&
                _main.GetCurrentState() != MainController.AppState.CalibrationProcess)
                next = "Для записи точки вернитесь на ИКСУ в «Поверка ПД»; повторная настройка не нужна. " + next;
            if (!IsAssessment && Ports != null && Ports.MarkersVisible && Ports.Pending != null)
            {
                string pair = Ports.Pending.Kind switch
                {
                    LabPortKind.Pump => "вход коллектора",
                    LabPortKind.Collector => "пневматический выход помпы",
                    LabPortKind.Reference => "интерфейс «Инт» ИКСУ",
                    LabPortKind.Interface => "цифровой выход ПДЭ",
                    LabPortKind.Sensor => "измерительный вход тока ИКСУ",
                    _ => "токовый выход выбранного датчика"
                };
                next = "Выбран разъём «" + Ports.Pending.Title + "». Наведитесь на голубую метку: " + pair + ", нажмите [" + SettingsManager.interactKey + "]. [Esc] — отмена.";
            }
            if (!IsAssessment && Ports != null && Ports.MarkersVisible && Ports.Pending == null &&
                LabConnectionStage.Action(Session, CanDisconnectPressureLine) == LabConnectionAction.Assemble &&
                (!Session.PneumaticConnected || !Session.ReferenceConnected || !Session.Definition.Mechanical && !Session.SignalConnected))
                next += " Голубые метки — два конца соединения. Наведитесь на первый, нажмите [" + SettingsManager.interactKey + "], затем выберите второй той же клавишей.";
            if (Session.CanFinish && !Session.ShutdownCompleted)
            {
                int step = !CanDisconnectPressureLine ? 1 : !Session.ZeroChecked ? 2 : Session.ValveOpen ? 3 :
                    Session.SignalConnected ? 4 : Session.ReferenceConnected ? 5 : Session.PneumaticConnected ? 6 : IsIksuPowered ? 7 : 8;
                next = "Шаг " + step + "/8. " + next;
            }
            LearningNextAction = next;
            _learningText.text = "<b>" + (Session.CanFinish ? "ЗАВЕРШЕНИЕ" : "ОБУЧЕНИЕ") + " · " + PhaseText() + "</b>\n\n" + next;
            RefreshCompletionAction();
            var canvasSize = ((RectTransform)_canvas.transform).rect.size;
            float guideWidth = Mathf.Min(420f, canvasSize.x * (canvasSize.y > canvasSize.x ? 0.39f : 0.27f));
            var guideRect = (RectTransform)_learningCard.transform;
            guideRect.anchorMin = guideRect.anchorMax = guideRect.pivot = Vector2.one;
            guideRect.anchoredPosition = new Vector2(-canvasSize.x * 0.015f, -Mathf.Max(canvasSize.y * 0.15f, ((RectTransform)_statusPanel.transform).sizeDelta.y + 40f));
            guideRect.sizeDelta = new Vector2(guideWidth, Mathf.Max(140f, (_learningText.GetPreferredValues(_learningText.text, guideWidth * .92f - _learningText.margin.x - _learningText.margin.z - 5f, 1000f).y + 30f) / (Session.CanFinish ? .75f : .92f)));
            if (_completion != null) _completion.Refresh();
            RefreshManometerUi();
            if (!IsJournalOpen) return;
            RefreshLayout();
            float p = LabDefinition.Convert(_pressure.GetPressureInMPa(), "МПа", d.Unit);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>" + d.Title + "</b>\n" + d.Instrument + " · " + d.Lower + "…" + d.Upper + " " + d.Unit + " · допуск " + d.Accuracy.ToString("0.##", CultureInfo.InvariantCulture) + " %\n");
            if (!IsAssessment || Session.ShutdownCompleted) sb.AppendLine("<b>" + LabFaultModel.Title(Session.Fault) + "</b>\n" + LabFaultModel.Description(Session.Fault) + "\n");
            else sb.AppendLine("Состояние датчика скрыто до завершения проверки.\n");
            sb.AppendLine("<b>" + LabGuidance.ModeTitle(Session.Mode) + "</b>\n" + next + "\n");
            sb.AppendLine(IsAssessment ? "Настройки ИКСУ проверяются при запуске поверки.\n" :
                "Настройки ИКСУ: " + (_menu.LaboratorySettingsMatch() ? "соответствуют заданию" : "не подтверждены") + ".\n");
            if (!IsAssessment)
            {
            sb.AppendLine("<b>Подготовка</b>\nVP-020 → ПДЭ → шланг → коллектор → вентиль → прибор.\n" + d.Reference + " → кабель ПДЭ → «Инт» ИКСУ.");
            sb.AppendLine("На стенде выберите первый разъём клавишей взаимодействия, затем второй. Повторное нажатие отменяет выбор; Esc — отмена. Зелёный ободок означает подключение. Для отключения нажмите на подключённый разъём. Перед снятием шланга сбросьте давление и в коллекторе, и в приборе.\n");
            sb.AppendLine(d.Mechanical ? "Токовый кабель не нужен. Показание стрелки внесите вручную.\n" : "Датчик → розетка (− слева, + справа) → измерительный вход ИКСУ. Выход 4–20 мА.\n");
            sb.AppendLine("Опробование: " + d.TrialPressure + " " + d.Unit + ", затем сброс до 0.\nТочки устанавливайте по эталону. После прямого хода — 5 минут при " + d.HoldPressure + " " + d.Unit + ". Затем обратный ход.\n");
            if (d.Mechanical) sb.AppendLine("<color=#F3CE86>В пособии точки заканчиваются на 4, диапазон прибора — 0…6. Выдержка при 6; погрешность и вариация нормируются на 6.</color>\n");
            if (d.Kind == LabKind.Vacuum77) sb.AppendLine("Вакуум: переключите помпу, начните с −85 кПа. При проходе через 0 переключите на давление. НПИ −100 применяется в расчётах, предел помпы −88 кПа.\n");
            }
            else
            {
                var targets = new List<string>();
                for (int i = 0; i < d.PointCount; i++) targets.Add(d.Target(i).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("<b>Задание</b>\nКонтрольные точки: " + string.Join("; ", targets) + " " + d.Unit +
                    ". Прямой и обратный ход, выдержка 300 с при " + d.HoldPressure + " " + d.Unit +
                    ".\nПособие: Маршалов, 2023, с. " + d.SourcePages + ".\nВыполнение процедуры: " + (Session.WorkCompleted ? "завершено" : "не завершено") +
                    ".\nОтклонённых действий: " + Session.RejectedActions + ".\n");
            }
            sb.AppendLine("<b>" + phase + "</b>\nДавление системы: " + p.ToString("0.###", CultureInfo.InvariantCulture) + " " + d.Unit);
            if (Session.Phase == LabPhase.Hold) sb.AppendLine("Непрерывная выдержка: " + Session.HoldElapsed.ToString("0") + "/300 с. Учебное время ×" + Session.TimeScale + ".");
            sb.AppendLine("\n<b>Протокол · " + (IsAssessment && !Session.FinalConclusionReady ? "Предварительное заключение; сформулируйте свой вывод" : Session.Verdict) + "</b>\n↑ прямой, ↓ обратный: эталон / прибор");
            foreach (var row in Session.Rows)
            {
                string forward = row.ForwardDone ? row.ReferenceForward.ToString("0.###") + " / " + row.ReadingForward.ToString("0.###") : "—";
                string backward = row.BackwardDone ? row.ReferenceBackward.ToString("0.###") + " / " + row.ReadingBackward.ToString("0.###") : "—";
                sb.AppendLine(row.Target + " " + d.Unit + "   ↑ " + forward + "   ↓ " + backward);
                if (row.ForwardDone || row.BackwardDone) sb.AppendLine("γ " + row.Gamma(d.Span).ToString("0.###") + " %   βприв " + (row.BackwardDone ? row.Variation(d.Span).ToString("0.###") + " %" : "—"));
            }
            sb.AppendLine("\nγmax=" + Session.MaximumGamma.ToString("0.###") + " %; βприв max=" + Session.MaximumVariation.ToString("0.###") + " %.\nОшибка = эталон − показание. Источник: Маршалов, 2023, с. " + d.SourcePages + ".");
            _description.text = sb.ToString();
            _description.text += "\n\n<b>Обоснование заключения</b>\n" + Session.VerdictExplanation;
            _feedback.text = Session.Message + (string.IsNullOrEmpty(_notice) ? "" : "\n" + _notice);
            string[] labels = {
                "Шланг: " + Yes(_pneumatic), "Эталон: " + Yes(_reference),
                d.Mechanical ? "Токовая цепь не нужна" : "Токовая цепь: " + Yes(_signal), "Полярность: " + (_polarity ? "− / +" : "+ / −"),
                "Вентиль: " + (_valve ? "открыт" : "закрыт"), "Опробование",
                "Помпа: " + (_pressure.VacuumMode ? "вакуум" : "давление"), "Ход помпы",
                "", "", "Сброс к нулю", "Время ×" + Session.TimeScale,
                "Начать поверку", "Записать точку", "Сохранить CSV", "Новый цикл" };
            if (IsAssessment) { labels[12] = "Запуск — на ИКСУ"; labels[13] = "Запись — на ИКСУ"; }
            for (int i = 0; i < _controls.Count; i++) _controls[i].GetComponentInChildren<TextMeshProUGUI>().text = labels[i];
            for (int i = 0; i < _labButtons.Count; i++)
                _labButtons[i].GetComponent<Image>().color = (int)d.Kind == i ? new Color32(57, 113, 145, 255) : new Color32(49, 79, 98, 255);
            for (int i = 0; i < _faultButtons.Count; i++)
            {
                _faultButtons[i].gameObject.SetActive(!IsAssessment);
                _faultButtons[i].interactable = Session.Phase == LabPhase.Preparation;
                _faultButtons[i].GetComponent<Image>().color = (int)Session.Fault == i ? new Color32(57, 113, 145, 255) : new Color32(49, 79, 98, 255);
            }
            for (int i = 0; i < _modeButtons.Count; i++)
            {
                _modeButtons[i].interactable = true;
                _modeButtons[i].GetComponent<Image>().color = (int)Session.Mode == i ? new Color32(57, 113, 145, 255) : new Color32(49, 79, 98, 255);
            }
            _controls[0].interactable = !IsAssessment;
            _controls[1].interactable = !IsAssessment;
            _controls[4].interactable = !IsAssessment;
            _controls[5].interactable = Session.ConnectionsReady && Session.Phase == LabPhase.Preparation;
            _controls[11].interactable = Session.Phase == LabPhase.Preparation || Session.Phase == LabPhase.Ready || Session.Phase == LabPhase.TrialPressure || Session.Phase == LabPhase.TrialZero;
            _controls[12].interactable = !IsAssessment && Session.Phase == LabPhase.Ready;
            _controls[13].interactable = !IsAssessment && (Session.Phase == LabPhase.Forward || Session.Phase == LabPhase.Backward) && _main.IsPowered;
            _controls[2].interactable = !IsAssessment && !d.Mechanical;
            _controls[3].interactable = !d.Mechanical;
            _controls[6].interactable = d.Kind == LabKind.Vacuum77;
            _controls[8].gameObject.SetActive(false); _controls[9].gameObject.SetActive(false);
            _manual.gameObject.SetActive(d.Mechanical);
        }

        private static string Yes(bool value) => value ? "подключён" : "отключён";

        private string PhaseText()
        {
            switch (Session.Phase)
            {
                case LabPhase.Preparation: return "Подготовка схемы";
                case LabPhase.TrialPressure: return "Опробование: подъём давления";
                case LabPhase.TrialZero: return "Опробование: сброс до нуля";
                case LabPhase.Ready: return "Готово к поверке";
                case LabPhase.Hold: return "Выдержка 5 минут";
                case LabPhase.Forward: case LabPhase.Backward:
                    return (Session.IsBackward ? "Обратный" : "Прямой") + " ход · точка " + (Session.Index + 1) + "/" + Session.Rows.Count + ": " + Session.Target + " " + Session.Definition.Unit;
                case LabPhase.Complete: return Session.WorkCompleted ? "Работа завершена · прибор: " + Session.Verdict : "Измерения завершены · выполните завершение работы";
                default: return "Цикл прерван";
            }
        }

        private void BuildUi()
        {
            var root = new GameObject("Laboratory journal", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = root.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 200;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 1000); scaler.matchWidthOrHeight = 0.5f;
            if (FindObjectOfType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            _hud = Text(root.transform, "Laboratory status", 20, new Vector2(0.02f, 0.86f), new Vector2(0.72f, 0.98f));
            _hud.enableAutoSizing = true; _hud.fontSizeMin = 16; _hud.fontSizeMax = 20;
            _hud.raycastTarget = false;
            BuildStatusPanel(root.transform);
            _learningCard = new GameObject("Learning next action", typeof(RectTransform), typeof(Image));
            _learningCard.transform.SetParent(root.transform, false);
            Anchor(_learningCard.GetComponent<RectTransform>(), new Vector2(0.73f, 0.55f), new Vector2(0.985f, 0.85f));
            _learningCard.GetComponent<Image>().color = new Color32(20, 29, 38, 238);
            _learningCard.GetComponent<Image>().raycastTarget = false;
            _learningText = Text(_learningCard.transform, "Next action", 22, new Vector2(0.025f, 0.03f), new Vector2(0.975f, 0.97f));
            _learningText.fontSize = 20;
            BuildCompletionAction();
            BuildManometerUi(root.transform);
            _sheet = new GameObject("Journal sheet", typeof(RectTransform), typeof(Image));
            _sheet.transform.SetParent(root.transform, false);
            _panel = _sheet.GetComponent<RectTransform>(); Anchor(_panel, new Vector2(0.025f, 0.025f), new Vector2(0.975f, 0.975f));
            _sheet.GetComponent<Image>().color = new Color32(20, 29, 38, 252);
            var completion = ButtonAt(_sheet.transform, "Завершение и протокол", new Vector2(0.025f, 0.92f), new Vector2(0.38f, 0.98f), OpenCompletion);
            _completionButton = (RectTransform)completion.transform;
            _heading = completion.GetComponentInChildren<TextMeshProUGUI>();
            _modePrompt = new GameObject("Confirm mode change", typeof(RectTransform), typeof(Image));
            _modePrompt.transform.SetParent(_sheet.transform, false);
            Anchor(_modePrompt.GetComponent<RectTransform>(), new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.75f));
            _modePrompt.GetComponent<Image>().color = new Color32(20, 29, 38, 255);
            Text(_modePrompt.transform, "Explanation", 24, new Vector2(0.04f, 0.35f), new Vector2(0.96f, 0.95f)).text =
                "Для смены режима нужно завершить текущий цикл. Измерения сохранятся в отдельном протоколе. Сначала сбросьте давление, проверьте ноль и отключите оборудование.";
            ButtonAt(_modePrompt.transform, "Завершить текущий цикл", new Vector2(0.04f, 0.07f), new Vector2(0.62f, 0.27f), ConfirmModeChange);
            ButtonAt(_modePrompt.transform, "Продолжить работу", new Vector2(0.65f, 0.07f), new Vector2(0.96f, 0.27f),
                () => { _requestedMode = null; _modePrompt.SetActive(false); });
            _modePrompt.SetActive(false);
            for (int i = 0; i < 2; i++)
            {
                var mode = (LabMode)i;
                _modeButtons.Add(ButtonAt(_sheet.transform, LabGuidance.ModeTitle(mode), new Vector2(0.40f + i * 0.19f, 0.92f),
                    new Vector2(0.58f + i * 0.19f, 0.98f), () => SelectMode(mode)));
            }
            _close = ButtonAt(_sheet.transform, "Закрыть [J / Esc]", new Vector2(0.79f, 0.92f), new Vector2(0.975f, 0.98f), () => SetJournalOpen(false));
            for (int i = 0; i < 3; i++)
            {
                var kind = (LabKind)i;
                var definition = LabDefinition.Get(kind);
                string label = definition.Number + ". " + definition.Title;
                _labButtons.Add(ButtonAt(_sheet.transform, label, new Vector2(0.025f + i * 0.318f, 0.845f), new Vector2(0.325f + i * 0.318f, 0.91f), () => Select(kind)));
            }
            var scrollGo = new GameObject("Method and protocol", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            for (int i = 0; i < 4; i++)
            {
                var fault = (LabFault)i;
                _faultButtons.Add(ButtonAt(_sheet.transform, LabFaultModel.Title(fault),
                    new Vector2(0.025f + i * 0.24f, 0.775f), new Vector2(0.255f + i * 0.24f, 0.825f), () => SelectFault(fault)));
            }
            scrollGo.transform.SetParent(_sheet.transform, false);
            Anchor(scrollGo.GetComponent<RectTransform>(), new Vector2(0.025f, 0.035f), new Vector2(0.60f, 0.77f));
            _scrollRect = scrollGo.GetComponent<RectTransform>();
            scrollGo.GetComponent<Image>().color = new Color32(28, 40, 51, 255);
            _description = Text(scrollGo.transform, "Method", 21, Vector2.zero, Vector2.one);
            var content = _description.rectTransform; content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1); content.sizeDelta = new Vector2(-24, 0); content.anchoredPosition = new Vector2(0, -10);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _description.raycastTarget = true;
            var barGo = new GameObject("Protocol scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            barGo.transform.SetParent(scrollGo.transform, false);
            Anchor(barGo.GetComponent<RectTransform>(), new Vector2(0.982f, 0.01f), new Vector2(0.998f, 0.99f));
            barGo.GetComponent<Image>().color = new Color32(35, 51, 64, 255);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image)); handle.transform.SetParent(barGo.transform, false);
            Anchor(handle.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            handle.GetComponent<Image>().color = new Color32(103, 146, 168, 255);
            var bar = barGo.GetComponent<Scrollbar>(); bar.handleRect = handle.GetComponent<RectTransform>(); bar.targetGraphic = handle.GetComponent<Image>(); bar.direction = Scrollbar.Direction.BottomToTop;
            var scroll = scrollGo.GetComponent<ScrollRect>(); scroll.verticalScrollbar = bar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide; scroll.content = content; scroll.viewport = scrollGo.GetComponent<RectTransform>(); scroll.horizontal = false; scroll.scrollSensitivity = 32;
            Action[] actions = {
                () => ConfigureConnections(!_pneumatic, _reference, _signal, _polarity, _valve), () => { _reference = !_reference; ApplyConnections(); },
                () => { _signal = !_signal; ApplyConnections(); }, () => { _polarity = !_polarity; ApplyConnections(); },
                () => { _valve = !_valve; ApplyConnections(); }, Prepare,
                () => _pressure.SetVacuumMode(!_pressure.VacuumMode), () => _pressure.IncreasePressureOnce(),
                () => SetTestPressure(), () => SetTestPressure(),
                () => _pressure.VentTowardsZero(10f * 0.001f), () => Session.SetTimeScale(Session.TimeScale == 1 ? 10 : 1),
                BeginCalibration, () => _main.RecordLaboratoryPoint(), () => SaveProtocol(), NewCycle };
            for (int i = 0; i < actions.Length; i++)
            {
                float x = 0.625f + (i % 2) * 0.177f, top = 0.77f - (i / 2) * 0.060f;
                var action = actions[i];
                _controls.Add(ButtonAt(_sheet.transform, "", new Vector2(x, top - 0.055f), new Vector2(x + 0.167f, top), () => { action(); RefreshUi(); }));
            }
            var inputGo = new GameObject("Mechanical reading", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputGo.transform.SetParent(_sheet.transform, false);
            Anchor(inputGo.GetComponent<RectTransform>(), new Vector2(0.625f, 0.225f), new Vector2(0.97f, 0.285f));
            inputGo.GetComponent<Image>().color = new Color32(47, 63, 76, 255);
            var inputText = Text(inputGo.transform, "Value", 22, new Vector2(0.03f, 0), new Vector2(0.97f, 1));
            var placeholder = Text(inputGo.transform, "Hint", 19, new Vector2(0.03f, 0), new Vector2(0.97f, 1));
            placeholder.text = "Показание стрелки, кгс/см²"; placeholder.color = new Color32(180, 194, 202, 255);
            _manual = inputGo.GetComponent<TMP_InputField>(); _manual.textViewport = inputGo.GetComponent<RectTransform>();
            _manual.textComponent = inputText; _manual.placeholder = placeholder; _manual.characterLimit = 12;
            _manual.onValueChanged.AddListener(value =>
            {
                SetManualReadingText(value);
            });
            _feedback = Text(_sheet.transform, "Feedback", 19, new Vector2(0.625f, 0.035f), new Vector2(0.97f, 0.21f));
            _feedback.overflowMode = TextOverflowModes.Masking;
            _feedback.enableAutoSizing = true; _feedback.fontSizeMin = 14; _feedback.fontSizeMax = 19;
            _completion = gameObject.AddComponent<LabCompletionPanel>();
            _completion.Initialize(this, _sheet.transform, _font);
            _sheet.SetActive(false);
        }

        public void RefreshLayout()
        {
            if (_panel == null || _manual == null) return;
            Vector2 size = _panel.rect.size;
            if ((size - _layoutSize).sqrMagnitude < 1f) return;
            _layoutSize = size;
            bool portrait = size.x < size.y;
            if (_completion != null) _completion.RefreshLayout(portrait);
            Anchor(_completionButton, new Vector2(0.025f, portrait ? 0.955f : 0.92f), new Vector2(0.38f, 0.985f));
            _heading.enableAutoSizing = true; _heading.fontSizeMin = 16; _heading.fontSizeMax = 24;
            for (int i = 0; i < _modeButtons.Count; i++)
                Anchor((RectTransform)_modeButtons[i].transform, new Vector2(0.40f + i * 0.19f, portrait ? 0.955f : 0.92f), new Vector2(0.58f + i * 0.19f, 0.985f));
            Anchor((RectTransform)_close.transform, new Vector2(0.79f, portrait ? 0.955f : 0.92f), new Vector2(0.975f, 0.985f));
            for (int i = 0; i < _labButtons.Count; i++)
            {
                if (portrait)
                    Anchor((RectTransform)_labButtons[i].transform, new Vector2(0.025f, 0.915f - i * 0.04f), new Vector2(0.975f, 0.95f - i * 0.04f));
                else
                    Anchor((RectTransform)_labButtons[i].transform, new Vector2(0.025f + i * 0.318f, 0.845f), new Vector2(0.325f + i * 0.318f, 0.91f));
            }
            for (int i = 0; i < _faultButtons.Count; i++)
                Anchor((RectTransform)_faultButtons[i].transform, new Vector2(0.025f + i * 0.24f, 0.78f), new Vector2(0.255f + i * 0.24f, 0.825f));
            Anchor(_scrollRect, new Vector2(0.025f, portrait ? 0.50f : 0.035f), new Vector2(portrait ? 0.975f : 0.60f, 0.77f));
            for (int i = 0; i < _controls.Count; i++)
            {
                if (i == 8 || i == 9) continue;
                int slot = i > 9 ? i - 2 : i;
                float x = portrait ? 0.025f + (slot % 2) * 0.48f : 0.625f + (slot % 2) * 0.177f;
                float top = portrait ? 0.49f - (slot / 2) * 0.046f : 0.77f - (slot / 2) * 0.060f;
                Anchor((RectTransform)_controls[i].transform, new Vector2(x, top - (portrait ? 0.037f : 0.055f)), new Vector2(x + (portrait ? 0.47f : 0.167f), top));
            }
            Anchor(_manual.GetComponent<RectTransform>(), new Vector2(portrait ? 0.025f : 0.625f, portrait ? 0.075f : 0.225f), new Vector2(0.97f, portrait ? 0.115f : 0.285f));
            Anchor(_feedback.rectTransform, new Vector2(portrait ? 0.025f : 0.625f, portrait ? 0.015f : 0.035f), new Vector2(0.97f, portrait ? 0.07f : 0.21f));
        }

        private TextMeshProUGUI Text(Transform parent, string name, int size, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>(); text.font = _font; text.fontSize = size;
            text.color = new Color32(230, 237, 240, 255); text.enableWordWrapping = true; text.richText = true;
            text.raycastTarget = false; text.margin = new Vector4(7, 5, 7, 5); Anchor(text.rectTransform, min, max);
            return text;
        }

        private Button ButtonAt(Transform parent, string label, Vector2 min, Vector2 max, Action action)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            Anchor(go.GetComponent<RectTransform>(), min, max); go.GetComponent<Image>().color = new Color32(49, 79, 98, 255);
            var text = Text(go.transform, "Label", 20, Vector2.zero, Vector2.one); text.text = label;
            text.alignment = TextAlignmentOptions.Midline; text.enableAutoSizing = true; text.fontSizeMin = 13; text.fontSizeMax = 20;
            var button = go.GetComponent<Button>(); button.targetGraphic = go.GetComponent<Image>(); button.onClick.AddListener(() => action());
            return button;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
