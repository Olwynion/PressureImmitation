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
    public sealed class LabWorkbench : MonoBehaviour
    {
        private MenuSystem _menu;
        private MainController _main;
        private PressureController _pressure;
        private ThreeD.AnalogGaugeVisual _gauge;
        private ThreeD.PressureReadout[] _readouts;
        private Transform _signalCable, _hose;
        private LabConnectionVisuals _connections;
        public LabValveBank Valves { get; private set; }
        private Canvas _canvas;
        private RectTransform _panel;
        private GameObject _sheet;
        private TextMeshProUGUI _hud, _description, _feedback, _heading;
        private RectTransform _scrollRect;
        private Button _close;
        private readonly List<Button> _labButtons = new List<Button>();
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
            if (bridge != null) bridge.BindLaboratory(this, menu);
            if (_gauge != null) _gauge.BindLaboratory(this);
            foreach (var readout in _readouts) readout.BindLaboratory(this);
            _connections = gameObject.AddComponent<LabConnectionVisuals>();
            _connections.Initialize(_signalCable, _readouts);
            Valves = gameObject.AddComponent<LabValveBank>();
            Valves.InitializeScene();
            BuildUi();
            Select(LabKind.Pressure76);
        }

        public void Select(LabKind kind)
        {
            if (_menu == null) return;
            if (Session != null && (Session.Phase == LabPhase.Forward || Session.Phase == LabPhase.Hold || Session.Phase == LabPhase.Backward))
            {
                _notice = "Сначала завершите или прервите текущую поверку кнопкой «Новый цикл»";
                return;
            }
            bool endingValveInteraction = Valves.Count > 0 && Valves.SelectedIndex != LabValveBank.BranchFor(kind) &&
                Valves.Branch(Valves.SelectedIndex) != null && Valves.Branch(Valves.SelectedIndex).IsActive;
            _menu.SelectLaboratory(kind);
            foreach (var readout in _readouts) readout.RefreshLaboratoryLabels();
            _pneumatic = _reference = _signal = _valve = false; _polarity = true;
            _sensorBackward = false;
            HasManualReading = false;
            if (_manual != null) _manual.SetTextWithoutNotify("");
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
            if (Time.timeScale > 0f && Input.GetKeyDown(KeyCode.J) && (_manual == null || !_manual.isFocused)) SetJournalOpen(!IsJournalOpen);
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
                Session.Observe(p, Time.deltaTime);
                if (Session.Phase == LabPhase.Preparation || Session.Phase == LabPhase.Cancelled)
                    _menu.GetCalibrationData().isCalibrationActive = false;
            }
            _refresh -= Time.unscaledDeltaTime;
            if (_refresh <= 0) { _refresh = 0.15f; RefreshUi(); }
        }

        public float SensorReadingMpa(float physicalMpa)
        {
            Valves.Observe(_pneumatic ? physicalMpa : 0f);
            physicalMpa = Valves.SelectedPressure;
            var definition = Session.Definition;
            float value = LabDefinition.Convert(physicalMpa, "МПа", definition.Unit);
            // Фиксированная характеристика и гистерезис позволяют повторить учебный эксперимент.
            float error = definition.Span * (0.001f + 0.001f * Mathf.Sin(value / definition.Span * Mathf.PI));
            // Закрытие вентиля прерывает поверку, но не меняет состояние запертого датчика.
            if (Valves.SelectedOpen) _sensorBackward = Session.IsBackward;
            if (_sensorBackward) error += definition.Span * 0.001f;
            float reading = value + error;
            if (definition.Mechanical) reading = Mathf.Round(reading * 100f) / 100f;
            return LabDefinition.Convert(reading, definition.Unit, "МПа");
        }

        public bool TryManualReading(out float reading)
        {
            reading = ManualReading;
            if (!HasManualReading) { _notice = "Для 7.5 считайте стрелку и введите показание в журнале [J]"; return false; }
            return true;
        }

        public bool ValidatePumpMode()
        {
            if (Session.Definition.Kind != LabKind.Vacuum77 || Mathf.Abs(Session.Target) < 0.001f) return true;
            if (_pressure.VacuumMode == (Session.Target < 0f)) return true;
            _notice = Session.Target < 0f ? "Переключите помпу в режим вакуума" : "Переключите помпу в режим давления";
            return false;
        }

        public void OnPointRecorded()
        {
            HasManualReading = false;
            if (_manual != null) _manual.SetTextWithoutNotify("");
            _notice = "";
            if (Session.Complete)
            {
                _menu.AddToArchive("ЛР " + Session.Definition.Number, Session.Verdict, "ЛР " + Session.Definition.Number + "\n" + Session.Verdict + "\nПогр: " + Session.MaximumGamma.ToString("0.###") + "%\nВар: " + Session.MaximumVariation.ToString("0.###") + "%\nПолный CSV: журнал [J]");
                SaveProtocol();
            }
            RefreshUi();
        }

        public void ConfigureConnections(bool pneumatic, bool reference, bool signal, bool polarity, bool valve)
        {
            _pneumatic = pneumatic; _reference = reference; _signal = signal; _polarity = polarity; _valve = valve;
            ApplyConnections();
        }

        private void ApplyConnections(bool setValve = true)
        {
            if (Session.ValveOpen) _sensorBackward = Session.IsBackward;
            if (setValve)
            {
                Valves.Observe(_pneumatic ? _pressure.GetPressureInMPa() : 0f);
                Valves.SetSelectedOpen(_valve);
            }
            Session.SetConnections(_pneumatic, _reference, _signal, _polarity, _valve);
            if (_hose != null) _hose.gameObject.SetActive(_pneumatic);
            if (_signalCable != null) _signalCable.gameObject.SetActive(_signal && !Session.Definition.Mechanical);
            _connections.Apply(Session);
            _notice = "";
        }

        private void Prepare()
        {
            _notice = "";
            Session.Prepare();
        }

        public void BeginCalibration()
        {
            if (!_main.IsPowered)
            {
                _notice = "Включите ИКСУ-260 кнопкой ON/OFF"; return;
            }
            _notice = "";
            _main.StartCalibration();
        }

        private void NewCycle()
        {
            if (Session.Phase != LabPhase.Preparation)
            {
                Session.Cancel();
                SaveProtocol();
            }
            _main.StopCalibration();
            var kind = Session.Definition.Kind;
            _menu.SelectLaboratory(kind);
            _pressure.ResetPressure();
            Valves.ResetPressure();
            _pneumatic = _reference = _signal = _valve = false;
            _sensorBackward = false;
            ApplyConnections(); HasManualReading = false;
            _notice = "Новый цикл. Подготовьте схему";
        }

        public string SaveProtocol()
        {
            try
            {
                string directory = Path.Combine(Application.persistentDataPath, "LaboratoryProtocols");
                Directory.CreateDirectory(directory);
                string name = "Lab_" + Session.Definition.Number.Replace('.', '_') + "_" + Session.StartedUtc.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                string path = Path.Combine(directory, name + ".csv");
                File.WriteAllText(path, Session.ExportCsv(), new System.Text.UTF8Encoding(true));
                _notice = "CSV сохранён в LaboratoryProtocols:\n" + name + ".csv";
                Debug.Log("Протокол лабораторной: " + path);
                return path;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _notice = "Не удалось сохранить протокол: " + ex.Message;
                return null;
            }
        }

        public void SetJournalOpen(bool open)
        {
            if (IsJournalOpen == open) return;
            _sheet.SetActive(open);
            if (open)
            {
                _previousLock = Cursor.lockState; _previousCursor = Cursor.visible;
                foreach (var behaviour in FindObjectsOfType<MonoBehaviour>())
                {
                    if (behaviour is PlayerController || behaviour is FirstPersonCameraController ||
                        behaviour is InteractionSystem || behaviour is IKSU_UI_Controller || behaviour is PauseMenu || behaviour is PumpController || behaviour is ValveController)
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
            }
        }

        private void OnDestroy()
        {
            foreach (var behaviour in _suspended) if (behaviour != null) behaviour.enabled = true;
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        private void RefreshUi()
        {
            if (Session == null || _hud == null) return;
            var d = Session.Definition;
            string phase = PhaseText();
            _hud.text = "ЛР " + d.Number + " · " + d.Title + "\n[J] Журнал и выбор работы · " + phase;
            _hud.enabled = Time.timeScale > 0f && !IsJournalOpen;
            if (!IsJournalOpen) return;
            RefreshLayout();
            float p = LabDefinition.Convert(_pressure.GetPressureInMPa(), "МПа", d.Unit);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>" + d.Title + "</b>\n" + d.Instrument + " · " + d.Lower + "…" + d.Upper + " " + d.Unit + " · допуск " + d.Accuracy.ToString("0.##", CultureInfo.InvariantCulture) + " %\n");
            sb.AppendLine("<b>Подготовка</b>\nVP-020 → ПДЭ → шланг → коллектор → вентиль → прибор.\n" + d.Reference + " → кабель ПДЭ → «Инт» ИКСУ.");
            sb.AppendLine(d.Mechanical ? "Токовый кабель не нужен. Показание стрелки внесите вручную.\n" : "Датчик → розетка (− слева, + справа) → измерительный вход ИКСУ. Выход 4–20 мА.\n");
            sb.AppendLine("Опробование: " + d.TrialPressure + " " + d.Unit + ", затем сброс до 0.\nТочки устанавливайте по эталону. После прямого хода — 5 минут при " + d.HoldPressure + " " + d.Unit + ". Затем обратный ход.\n");
            if (d.Mechanical) sb.AppendLine("<color=#F3CE86>В пособии точки заканчиваются на 4, диапазон прибора — 0…6. Выдержка при 6; погрешность и вариация нормируются на 6.</color>\n");
            if (d.Kind == LabKind.Vacuum77) sb.AppendLine("Вакуум: переключите помпу, начните с −85 кПа. При проходе через 0 переключите на давление. НПИ −100 применяется в расчётах, предел помпы −88 кПа.\n");
            sb.AppendLine("<b>" + phase + "</b>\nДавление системы: " + p.ToString("0.###", CultureInfo.InvariantCulture) + " " + d.Unit);
            if (Session.Phase == LabPhase.Hold) sb.AppendLine("Непрерывная выдержка: " + Session.HoldElapsed.ToString("0") + "/300 с. Учебное время ×" + Session.TimeScale + ".");
            sb.AppendLine("\n<b>Протокол · " + Session.Verdict + "</b>\n↑ прямой, ↓ обратный: эталон / прибор");
            foreach (var row in Session.Rows)
            {
                string forward = row.ForwardDone ? row.ReferenceForward.ToString("0.###") + " / " + row.ReadingForward.ToString("0.###") : "—";
                string backward = row.BackwardDone ? row.ReferenceBackward.ToString("0.###") + " / " + row.ReadingBackward.ToString("0.###") : "—";
                sb.AppendLine(row.Target + " " + d.Unit + "   ↑ " + forward + "   ↓ " + backward);
                if (row.ForwardDone || row.BackwardDone) sb.AppendLine("γ " + row.Gamma(d.Span).ToString("0.###") + " %   β " + (row.BackwardDone ? row.Variation(d.Span).ToString("0.###") + " %" : "—"));
            }
            sb.AppendLine("\nγmax=" + Session.MaximumGamma.ToString("0.###") + " %; βmax=" + Session.MaximumVariation.ToString("0.###") + " %.\nОшибка = эталон − показание. Источник: Маршалов, 2023, с. " + d.SourcePages + ".");
            _description.text = sb.ToString();
            _feedback.text = Session.Message + (string.IsNullOrEmpty(_notice) ? "" : "\n" + _notice);
            string[] labels = {
                "Шланг: " + Yes(_pneumatic), "Эталон: " + Yes(_reference),
                d.Mechanical ? "Токовая цепь не нужна" : "Токовая цепь: " + Yes(_signal), "Полярность: " + (_polarity ? "− / +" : "+ / −"),
                "Вентиль: " + (_valve ? "открыт" : "закрыт"), "Опробование",
                "Помпа: " + (_pressure.VacuumMode ? "вакуум" : "давление"), "Ход помпы",
                "Точная −0,2 кПа", "Точная +0,2 кПа", "Сброс к нулю", "Время ×" + Session.TimeScale,
                "Начать поверку", "Записать точку", "Сохранить CSV", "Новый цикл" };
            for (int i = 0; i < _controls.Count; i++) _controls[i].GetComponentInChildren<TextMeshProUGUI>().text = labels[i];
            for (int i = 0; i < _labButtons.Count; i++)
                _labButtons[i].GetComponent<Image>().color = (int)d.Kind == i ? new Color32(57, 113, 145, 255) : new Color32(49, 79, 98, 255);
            _controls[5].interactable = Session.ConnectionsReady && Session.Phase == LabPhase.Preparation;
            _controls[11].interactable = Session.Phase == LabPhase.Preparation || Session.Phase == LabPhase.Ready || Session.Phase == LabPhase.TrialPressure || Session.Phase == LabPhase.TrialZero;
            _controls[12].interactable = Session.Phase == LabPhase.Ready;
            _controls[13].interactable = (Session.Phase == LabPhase.Forward || Session.Phase == LabPhase.Backward) && _main.IsPowered;
            _controls[2].interactable = !d.Mechanical;
            _controls[3].interactable = !d.Mechanical;
            _controls[6].interactable = d.Kind == LabKind.Vacuum77;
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
                case LabPhase.Complete: return "Завершено: " + Session.Verdict;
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
            _hud = Text(root.transform, "Laboratory status", 20, new Vector2(0.02f, 0.90f), new Vector2(0.72f, 0.98f));
            _hud.raycastTarget = false;
            _sheet = new GameObject("Journal sheet", typeof(RectTransform), typeof(Image));
            _sheet.transform.SetParent(root.transform, false);
            _panel = _sheet.GetComponent<RectTransform>(); Anchor(_panel, new Vector2(0.025f, 0.025f), new Vector2(0.975f, 0.975f));
            _sheet.GetComponent<Image>().color = new Color32(20, 29, 38, 252);
            _heading = Text(_sheet.transform, "Title", 28, new Vector2(0.025f, 0.92f), new Vector2(0.85f, 0.98f)); _heading.text = "Лабораторные работы · давление";
            _close = ButtonAt(_sheet.transform, "Закрыть [J / Esc]", new Vector2(0.79f, 0.92f), new Vector2(0.975f, 0.98f), () => SetJournalOpen(false));
            for (int i = 0; i < 3; i++)
            {
                var kind = (LabKind)i;
                var definition = LabDefinition.Get(kind);
                string label = definition.Number + ". " + definition.Title;
                _labButtons.Add(ButtonAt(_sheet.transform, label, new Vector2(0.025f + i * 0.318f, 0.845f), new Vector2(0.325f + i * 0.318f, 0.91f), () => Select(kind)));
            }
            var scrollGo = new GameObject("Method and protocol", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_sheet.transform, false);
            Anchor(scrollGo.GetComponent<RectTransform>(), new Vector2(0.025f, 0.035f), new Vector2(0.60f, 0.825f));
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
                () => { _pneumatic = !_pneumatic; ApplyConnections(); }, () => { _reference = !_reference; ApplyConnections(); },
                () => { _signal = !_signal; ApplyConnections(); }, () => { _polarity = !_polarity; ApplyConnections(); },
                () => { _valve = !_valve; ApplyConnections(); }, Prepare,
                () => _pressure.SetVacuumMode(!_pressure.VacuumMode), () => _pressure.IncreasePressureOnce(),
                () => _pressure.AdjustPressureMpa(-0.0002f), () => _pressure.AdjustPressureMpa(0.0002f),
                () => _pressure.VentTowardsZero(10f * 0.001f), () => Session.SetTimeScale(Session.TimeScale == 1 ? 10 : 1),
                BeginCalibration, () => _main.RecordLaboratoryPoint(), () => SaveProtocol(), NewCycle };
            for (int i = 0; i < actions.Length; i++)
            {
                float x = 0.625f + (i % 2) * 0.177f, top = 0.825f - (i / 2) * 0.067f;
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
                HasManualReading = float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float result) && LabDefinition.Finite(result);
                ManualReading = result;
            });
            _feedback = Text(_sheet.transform, "Feedback", 19, new Vector2(0.625f, 0.035f), new Vector2(0.97f, 0.21f));
            _feedback.overflowMode = TextOverflowModes.Masking;
            _feedback.enableAutoSizing = true; _feedback.fontSizeMin = 14; _feedback.fontSizeMax = 19;
            _sheet.SetActive(false);
        }

        public void RefreshLayout()
        {
            if (_panel == null || _manual == null) return;
            Vector2 size = _panel.rect.size;
            if ((size - _layoutSize).sqrMagnitude < 1f) return;
            _layoutSize = size;
            bool portrait = size.x < size.y;
            Anchor(_heading.rectTransform, new Vector2(0.025f, portrait ? 0.955f : 0.92f), new Vector2(0.78f, 0.985f));
            Anchor((RectTransform)_close.transform, new Vector2(0.79f, portrait ? 0.955f : 0.92f), new Vector2(0.975f, 0.985f));
            for (int i = 0; i < _labButtons.Count; i++)
            {
                if (portrait)
                    Anchor((RectTransform)_labButtons[i].transform, new Vector2(0.025f, 0.915f - i * 0.04f), new Vector2(0.975f, 0.95f - i * 0.04f));
                else
                    Anchor((RectTransform)_labButtons[i].transform, new Vector2(0.025f + i * 0.318f, 0.845f), new Vector2(0.325f + i * 0.318f, 0.91f));
            }
            Anchor(_scrollRect, new Vector2(0.025f, portrait ? 0.50f : 0.035f), new Vector2(portrait ? 0.975f : 0.60f, 0.825f));
            for (int i = 0; i < _controls.Count; i++)
            {
                float x = portrait ? 0.025f + (i % 2) * 0.48f : 0.625f + (i % 2) * 0.177f;
                float top = portrait ? 0.49f - (i / 2) * 0.046f : 0.825f - (i / 2) * 0.067f;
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
