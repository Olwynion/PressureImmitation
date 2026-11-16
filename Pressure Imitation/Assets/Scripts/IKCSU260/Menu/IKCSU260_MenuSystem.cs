using System.IO;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace IKCSU260.Menu
{
    public class MenuSystem : MonoBehaviour
    {
        #region Settings & Data
        [Header("Settings")]
        [Tooltip("Класс точности поверяемого датчика")]
        [SerializeField] private float defaultAccuracyClass = 0.5f;

        private DeviceSettings settings = new DeviceSettings();
        private CalibrationData calibrationData;
        
        // Menu State
        private MenuNode rootNode;
        private MenuNode currentNode;
        private int menuScrollOffset = 0;
        private const int MAX_VISIBLE_ITEMS = 5;

        // Results View State
        private bool isInResultsMode = false;
        private List<string> resultPages = new List<string>();
        private int currentResultPage = 0;

        // Archive Data
        private List<ArchiveRecord> archiveRecords = new List<ArchiveRecord>();
        private int nextRecordId = 1;
        #endregion

        #region Public Properties
        public global::Laboratory.LabWorkbench Workbench { get; private set; }
        public void AttachWorkbench(global::Laboratory.LabWorkbench workbench) { Workbench = workbench; }
        public global::Laboratory.LabSession Laboratory { get; private set; }
        public string LastCalibrationMessage { get; private set; }
        public bool LastSampleAccepted { get; private set; }
        public MenuNode CurrentNode => currentNode;
        public MenuNode SelectedChild => currentNode?.selectedChild;
        public bool IsInResultsMode => isInResultsMode;
        
        public DeviceSettings GetSettings() => settings;
        public CalibrationData GetCalibrationData() => calibrationData;
        public List<ArchiveRecord> GetArchiveRecords() => archiveRecords;
        
        public DateTime GetDeviceTime() => DateTime.Now + settings.timeOffset;
        public string GetSelectedItemId() => currentNode?.selectedChild?.id ?? "";
        private MainController.MainController mainController;
        #endregion

        #region Initialization
        public void Initialize()
        {
            mainController = FindObjectOfType<MainController.MainController>(true);
            emulationData = new EmulationData();
            calibrationData = new CalibrationData();
            CreateMenuStructure();
            ResetToMainMenu();
        }

        private void CreateMenuStructure()
        {
            rootNode = new MenuNode("root");
            var measurement = new MenuNode("measurement", "Измерение");
            var emulation = new MenuNode("emulation", "Эмуляция");
            var calibration = new MenuNode("calibration", "Поверка ПД");
            var setup = new MenuNode("setup", "Настройки");
            var archive = new MenuNode("archive", "Архив");
            var simulation = new MenuNode("simulation", "Симуляция");

            rootNode.AddChild(measurement);
            rootNode.AddChild(emulation);
            rootNode.AddChild(simulation);
            rootNode.AddChild(calibration);
            rootNode.AddChild(archive);
            rootNode.AddChild(setup);
            CreateSignalMenu(simulation, "Симуляция");

            CreateMeasurementMenu(measurement);
            CreateEmulationMenu(emulation);
            CreateCalibrationMenu(calibration);
            CreateSettingsMenu(setup);
            CreateArchiveMenu(archive);
            LoadDeviceState();
        }
        #endregion

        #region Menu Construction Helpers
        private void CreateMeasurementMenu(MenuNode parent)
        {
            CreateSignalMenu(parent, "Измерение");
            AddActionNode(parent, "Давление", () => mainController?.StartPressureMeasurement());
        }

        private void CreateEmulationMenu(MenuNode parent) => CreateSignalMenu(parent, "Эмуляция");

        // Реальные типы входных/выходных сигналов, пп. 2.5.4.1–2.5.4.3 РЭ.
        // Для температурных работ нужна отдельная схема; готовые демонстрационные значения не выдаются за измерения.
        private void CreateSignalMenu(MenuNode parent, string mode)
        {
            var resistance = new MenuNode(mode + "_tc", "ТС");
            parent.AddChild(resistance);
            foreach (string type in new[] { "Pt100 IEC(385)", "100П (Рус)", "50П (Рус)", "50М (1,428)", "50М (1,426)", "100М (1,428)", "100М (1,426)" })
            {
                string value = type;
                AddActionNode(resistance, value, () => ExplainSignalScope(mode, value));
            }
            var thermocouple = new MenuNode(mode + "_tp", "ТП");
            parent.AddChild(thermocouple);
            foreach (string type in new[] { "ТЖК J", "ТХА К", "ТПР В", "ТВР А1", "ТПП S", "ТХК L", "ТМК T", "ТНН N" })
            {
                string value = type;
                var compensation = new MenuNode(value);
                thermocouple.AddChild(compensation);
                AddActionNode(compensation, "Автоматическая", () => ExplainSignalScope(mode, value));
                AddActionNode(compensation, "Ручная", () => ExplainSignalScope(mode, value));
            }
            foreach (string type in new[] { "Милливольты", "Миллиамперы", "Ом" })
            {
                string value = type;
                AddActionNode(parent, value, () => ExplainSignalScope(mode, value));
            }
        }

        private void ExplainSignalScope(string mode, string type)
        {
            mainController?.ShowMessage(mode + "\n" + type + "\nОтдельная схема\nвне ЛР 7.5–7.7", 2f);
        }

        // Последовательность диалогов по НКГЖ.408741.003РЭ2, п. 2.5.4.4.
        private readonly Dictionary<string, MenuNode> _pressureSetupPages = new Dictionary<string, MenuNode>();
        public MenuNode PressureSetupPage(string id) => _pressureSetupPages[id];
        public bool PressureVerificationConfigured { get; private set; }

        private void OpenPressurePage(MenuNode page)
        {
            currentNode = page;
            menuScrollOffset = 0;
        }

        private void CreateCalibrationMenu(MenuNode parent)
        {
            _pressureSetupPages.Clear();
            _pressureSetupPages["Тип датчика"] = parent;
            var reference = new MenuNode("Эталонный датчик");
            var units = new MenuNode("Единицы поверяемого", "Поверяем. датчик");
            var signal = new MenuNode("Выходной сигнал", "Поверяем. датчик");
            reference.parent = parent; units.parent = reference; signal.parent = units;
            _pressureSetupPages[reference.id] = reference;
            _pressureSetupPages[units.id] = units;
            _pressureSetupPages[signal.id] = signal;
            foreach (string type in new[] { "Электронный ПД", "Механический ПД" })
            {
                string value = type;
                AddActionNode(parent, value, () =>
                {
                    PressureVerificationConfigured = false;
                    calibrationData.testSensorType = value;
                    OpenPressurePage(reference);
                });
            }
            foreach (string unit in new[] { "кПа", "МПа" })
            {
                string value = unit;
                AddActionNode(reference, value, () =>
                {
                    calibrationData.refSensorUnit = value;
                    if (calibrationData.testSensorType == "Механический ПД")
                    {
                        // У механического прибора собственная шкала; ИКСУ не запрашивает её пределы.
                        if (Laboratory != null)
                        {
                            calibrationData.testSensorUnit = Laboratory.Definition.Unit;
                            calibrationData.lowerLimit = Laboratory.Definition.Lower;
                            calibrationData.upperLimit = Laboratory.Definition.Upper;
                        }
                        CompletePressureSetup();
                    }
                    else OpenPressurePage(units);
                });
            }
            foreach (string unit in new[] { "кПа", "МПа", "кгс/см²", "кгс/м²", "мм.рт.ст.", "bar", "psi" })
            {
                string value = unit;
                AddActionNode(units, value, () => { calibrationData.testSensorUnit = value; OpenPressurePage(signal); });
            }
            foreach (string output in new[] { "0-5 мА", "4-20 мА" })
            {
                string value = output;
                AddActionNode(signal, value, () =>
                {
                    calibrationData.outputSignal = value;
                    mainController?.EnterRangeSetupMode();
                });
            }
        }

        public void CompletePressureSetup()
        {
            PressureVerificationConfigured = true;
            mainController?.EnterPressureVerification();
        }

        public void RestoreLaboratory(global::Laboratory.LabProgressFile saved)
        {
            Laboratory = global::Laboratory.LabSession.Restore(saved.Session);
            calibrationData = saved.Calibration;
            PressureVerificationConfigured = saved.Configured;
            ResetToMainMenu();
        }

        private void CreateSettingsMenu(MenuNode parent)
        {
            var mc = FindObjectOfType<MainController.MainController>(true);
            if (!mc) return;

            AddActionNode(parent, "Average", "Усреднение", mc.EnterSetupAverage);
            AddActionNode(parent, "Precision", "Точность", mc.EnterSetupPrecision);

            var relayNode = new MenuNode("RelayTest", "Тест реле");
            AddActionNode(relayNode, "RelayOn", "Включить", () => { settings.relayTest = true; mc.ShowMessage("Тест реле:\nВКЛЮЧЕН", 1.5f); });
            AddActionNode(relayNode, "RelayOff", "Выключить", () => { settings.relayTest = false; mc.ShowMessage("Тест реле:\nВЫКЛЮЧЕН", 1.5f); });
            parent.AddChild(relayNode);

            AddActionNode(parent, "Time", "Время", mc.EnterSetupTime);
            AddActionNode(parent, "Date", "Дата", mc.EnterSetupDate);

            var soundNode = new MenuNode("Sound", "Звук");
            AddActionNode(soundNode, "SoundOn", "Включить", () => { settings.soundEnabled = true; mc.ShowMessage("Звук:\nВКЛЮЧЕН", 1.5f); });
            AddActionNode(soundNode, "SoundOff", "Выключить", () => { settings.soundEnabled = false; mc.ShowMessage("Звук:\nВЫКЛЮЧЕН", 1.5f); });
            parent.AddChild(soundNode);

            AddActionNode(parent, "Contrast", "Контраст", mc.EnterSetupContrast);

            var autoOffNode = new MenuNode("AutoOff", "Автовыключение");
            AddActionNode(autoOffNode, "AutoOn", "Включить", () => { settings.autoOff = true; mc.ShowMessage("Автовыкл:\nВКЛЮЧЕНО", 1.5f); });
            AddActionNode(autoOffNode, "AutoOffVal", "Выключить", () => { settings.autoOff = false; mc.ShowMessage("Автовыкл:\nВЫКЛЮЧЕНО", 1.5f); });
            parent.AddChild(autoOffNode);

            AddActionNode(parent, "Info", "О приборе", mc.EnterInfoView);
        }

        private void CreateArchiveMenu(MenuNode parent)
        {
            var mc = FindObjectOfType<MainController.MainController>(true);
            AddActionNode(parent, "ArchiveView", "Просмотр архива", () => mc?.EnterArchiveList());
            var objects = new MenuNode("StandardObjects", "Станд. объекты");
            for (int i = 0; i < 10; i++)
            {
                int number = i;
                AddActionNode(objects, "Object" + i, "ОБСТ_" + i, () => { settings.archiveObject = "ОБСТ_" + number; SaveDeviceState(); mc?.ShowMessage(settings.archiveObject, 1f); });
            }
            parent.AddChild(objects);
            AddActionNode(parent, "UserObjects", "Польз. объекты", () => mc?.ShowMessage("Объекты с ПК\nне загружены", 2f));
            AddActionNode(parent, "ArchivePeriod", "Период записи", () => mc?.EnterArchiveParameter("Период записи, с", settings.archivePeriod, 0, 255, value => settings.archivePeriod = value));
            AddActionNode(parent, "SensorSerial", "Зав. номер датч.", () => mc?.EnterArchiveParameter("Зав. номер датч.", settings.sensorSerial, 0, 65535, value => settings.sensorSerial = value));
            AddActionNode(parent, "Ambient", "Твнешней среды", () => mc?.EnterArchiveParameter("Твнешней среды, °С", settings.ambientTemperature, -128, 127, value => settings.ambientTemperature = value));
            AddActionNode(parent, "ArchiveClear", "Удаление архива", () =>
            {
                if (Workbench != null) Workbench.AskDecision("Удалить все кадры архива ИКСУ? Протоколы лабораторных останутся сохранены.", () => { ClearArchive(); mc?.ShowMessage("Архив очищен", 2.0f); Workbench.SetJournalOpen(false); });
            });
        }

        private void AddActionNode(MenuNode parent, string id, string name, Action onSelect)
        {
            var node = new MenuNode(id, name);
            node.onSelect = onSelect;
            parent.AddChild(node);
        }
        
        // Перегрузка для быстрого создания узлов без кастомного DisplayName
        private void AddActionNode(MenuNode parent, string id, Action onSelect)
        {
            AddActionNode(parent, id, id, onSelect);
        }
        #endregion

        #region Navigation Logic
        public void NavigateUp() => HandleNavigation(false);
        public void NavigateDown() => HandleNavigation(true);

        private void HandleNavigation(bool isDown)
        {
            if (isInResultsMode)
            {
                if (isDown) ScrollResultsDown(); else ScrollResultsUp();
                return;
            }

            if (currentNode == null || currentNode.childCount == 0) return;

            MenuNode[] children = currentNode.GetChildren();
            int selectedIndex = GetCurrentSelectedIndex();
            
            // Циклический перебор
            int count = children.Length;
            selectedIndex = isDown ? (selectedIndex + 1) % count : (selectedIndex - 1 + count) % count;
            
            currentNode.selectedChild = children[selectedIndex];
            AdjustMenuScroll(selectedIndex);
        }

        public bool SelectCurrentItem()
        {
            if (isInResultsMode) return false;
            if (currentNode?.selectedChild == null || !currentNode.selectedChild.isSelectable) return false;
            if (currentNode.selectedChild.id == "calibration" && PressureVerificationConfigured &&
                calibrationData.isCalibrationActive && Laboratory != null &&
                (Laboratory.Phase == global::Laboratory.LabPhase.Forward || Laboratory.Phase == global::Laboratory.LabPhase.Hold || Laboratory.Phase == global::Laboratory.LabPhase.Backward))
            {
                mainController?.EnterPressureVerification();
                return false;
            }

            if (currentNode.selectedChild.childCount > 0)
            {
                currentNode = currentNode.selectedChild;
                menuScrollOffset = 0;
                return true;
            }

            var previous = currentNode;
            currentNode.selectedChild.onSelect?.Invoke();
            return currentNode != previous;
        }

        public bool GoBack()
        {
            if (isInResultsMode)
            {
                ExitResultsMode();
                return true;
            }

            if (currentNode != null && currentNode.parent != null)
            {
                currentNode = currentNode.parent;
                menuScrollOffset = 0;
                AdjustMenuScroll(GetCurrentSelectedIndex());
                return true;
            }

            if (currentNode != rootNode)
            {
                ResetToMainMenu();
                return true;
            }
            return false;
        }

        public void ResetToMainMenu()
        {
            currentNode = rootNode;
            if (currentNode != null) currentNode.selectedChild = currentNode.firstChild;
            ExitResultsMode();
            menuScrollOffset = 0;
        }
        #endregion

        #region Display Logic
        public string GetCurrentDisplayText()
        {
            if (isInResultsMode)
                return resultPages.Count > 0 ? resultPages[currentResultPage] : "";

            if (currentNode == null) return "";

            StringBuilder sb = new StringBuilder();
            
            if (currentNode.id == "root" || currentNode == rootNode)
            {
                sb.AppendLine("Главное меню");
            }
            else
            {
                sb.AppendLine(currentNode.displayName);
            }

            MenuNode[] children = currentNode.GetChildren();
            if (children.Length == 0)
            {
                sb.AppendLine("Нет подменю");
                return sb.ToString();
            }

            int end = Mathf.Min(menuScrollOffset + MAX_VISIBLE_ITEMS, children.Length);
            for (int i = menuScrollOffset; i < end; i++)
            {
                var child = children[i];
                string prefix = child == currentNode.selectedChild ? ">" : " ";
                sb.AppendLine(prefix + GetShortDisplayName(child));
            }

            return sb.ToString();
        }

        public string GetIndicatorText()
        {
            if (isInResultsMode)
                return resultPages.Count > 0 ? $"{currentResultPage + 1}/{resultPages.Count}" : "";

            if (currentNode == null || currentNode.childCount == 0) return "";
            
            if (currentNode.id == "root")
                return "1/6";

            int selected = GetCurrentSelectedIndex() + 1;
            int total = currentNode.childCount;
            bool canUp = menuScrollOffset > 0;
            bool canDown = menuScrollOffset + MAX_VISIBLE_ITEMS < total;

            string arrows = "";
            if (canUp) arrows += "↑";
            if (canDown) arrows += "↓";

            return string.IsNullOrEmpty(arrows) ? $"{selected}/{total}" : $"{selected}/{total} {arrows}";
        }

        private string GetShortDisplayName(MenuNode node)
        {
            return node.id switch
            {
                "Тип датчика" => "Тип датчика",
                "Эталонный датчик" => "Единицы эталона",
                "Единицы поверяемого" => "Единицы ПД",
                "Выходной сигнал" => "Вых. сигнал",
                "Пределы диапазона" => "Пределы",
                "Начать поверку" => "Начать",
                "Результаты" => "Результаты",
                _ => node.displayName
            };
        }

        private int GetCurrentSelectedIndex()
        {
            if (currentNode?.selectedChild == null) return 0;
            var children = currentNode.GetChildren();
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] == currentNode.selectedChild) return i;
            }
            return 0;
        }

        private void AdjustMenuScroll(int selectedIndex)
        {
            if (currentNode.childCount <= MAX_VISIBLE_ITEMS)
            {
                menuScrollOffset = 0;
                return;
            }

            if (selectedIndex < menuScrollOffset)
                menuScrollOffset = selectedIndex;
            else if (selectedIndex >= menuScrollOffset + MAX_VISIBLE_ITEMS)
                menuScrollOffset = selectedIndex - MAX_VISIBLE_ITEMS + 1;
        }
        #endregion

        #region Calibration Logic
        public void SelectLaboratory(global::Laboratory.LabKind kind, bool configureAutomatically = true)
        {
            PressureVerificationConfigured = false;
            Laboratory = new global::Laboratory.LabSession(global::Laboratory.LabDefinition.Get(kind));
            var definition = Laboratory.Definition;
            calibrationData = new CalibrationData
            {
                testSensorType = definition.Mechanical ? "Механический ПД" : "Электронный ПД",
                refSensorUnit = definition.ReferenceUnit, testSensorUnit = definition.Unit,
                outputSignal = "4-20 мА", lowerLimit = definition.Lower, upperLimit = definition.Upper
            };
            if (!configureAutomatically)
            {
                calibrationData.testSensorType = "";
                calibrationData.refSensorUnit = "";
                calibrationData.testSensorUnit = "";
                calibrationData.outputSignal = "";
                calibrationData.lowerLimit = 0f;
                calibrationData.upperLimit = 1f;
            }
            ExitResultsMode();
        }

        public bool LaboratorySettingsMatch()
        {
            if (Laboratory == null) return true;
            var d = Laboratory.Definition;
            return calibrationData.testSensorType == (d.Mechanical ? "Механический ПД" : "Электронный ПД") &&
                calibrationData.refSensorUnit == d.ReferenceUnit && calibrationData.testSensorUnit == d.Unit &&
                (d.Mechanical || calibrationData.outputSignal == "4-20 мА") &&
                Mathf.Approximately(calibrationData.lowerLimit, d.Lower) && Mathf.Approximately(calibrationData.upperLimit, d.Upper);
        }

        public void StartCalibrationProcess()
        {
            float span = calibrationData.upperLimit - calibrationData.lowerLimit;
            if (span <= 0f || !global::Laboratory.LabDefinition.Finite(span))
            {
                Laboratory?.RegisterRejectedAction();
                LastCalibrationMessage = "Неверные пределы диапазона";
                return;
            }
            if (Laboratory != null)
            {
                if (!LaboratorySettingsMatch()) { Laboratory.RegisterRejectedAction(); LastCalibrationMessage = "Настройки ИКСУ не соответствуют выбранной работе"; return; }
                if (!Laboratory.Begin()) { LastCalibrationMessage = Laboratory.Message; return; }
                Laboratory.ConfirmIksuConfiguration(calibrationData.testSensorType + " / эталон " + calibrationData.refSensorUnit +
                    " / прибор " + calibrationData.testSensorUnit + " / " + calibrationData.lowerLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    "…" + calibrationData.upperLimit.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    (Laboratory.Definition.Mechanical ? " / стрелка" : " / " + calibrationData.outputSignal));
            }
            calibrationData.ResetCalibration();
            int count = Laboratory != null ? Laboratory.Definition.PointCount : 7;
            for (int i = 0; i < count; i++)
                calibrationData.calibrationPoints.Add(new CalibrationPoint { targetPressure = Laboratory != null ?
                    Laboratory.Definition.Target(i) : calibrationData.lowerLimit + span * i / 6f });
            calibrationData.isCalibrationActive = true;
            LastCalibrationMessage = "Поверка начата";
        }

        public void SetCalibrationValue(float refVal, float testVal)
        {
            LastSampleAccepted = false;
            if (Laboratory != null && !LaboratorySettingsMatch())
            {
                Laboratory.RegisterRejectedAction();
                LastCalibrationMessage = "Настройки ИКСУ изменены. Запись отклонена";
                return;
            }
            if (!calibrationData.isCalibrationActive || calibrationData.currentCalibrationStep < 0 ||
                calibrationData.currentCalibrationStep >= calibrationData.calibrationPoints.Count ||
                !global::Laboratory.LabDefinition.Finite(refVal) || !global::Laboratory.LabDefinition.Finite(testVal)) return;
            float range = calibrationData.upperLimit - calibrationData.lowerLimit;
            if (range <= 0f || !global::Laboratory.LabDefinition.Finite(range)) return;
            if (Laboratory != null && !Laboratory.Record(refVal, testVal)) { LastCalibrationMessage = Laboratory.Message; return; }
            var pt = calibrationData.calibrationPoints[calibrationData.currentCalibrationStep];
            if (!pt.forwardCompleted)
            {
                pt.referenceValueForward = refVal; pt.testValueForward = testVal;
                pt.forwardError = Mathf.Abs(testVal - refVal); pt.forwardCompleted = true;
                calibrationData.currentCalibrationStep = Mathf.Min(calibrationData.currentCalibrationStep + 1, calibrationData.calibrationPoints.Count - 1);
            }
            else if (!pt.backwardCompleted)
            {
                pt.referenceValueBackward = refVal; pt.testValueBackward = testVal;
                pt.backwardError = Mathf.Abs(testVal - refVal);
                pt.variation = Mathf.Abs((pt.testValueForward - pt.referenceValueForward) -
                    (pt.testValueBackward - pt.referenceValueBackward)) / range * 100f;
                pt.relativeError = Mathf.Max(pt.forwardError, pt.backwardError) / range * 100f;
                pt.backwardCompleted = true;
                calibrationData.currentCalibrationStep--;
                if (calibrationData.currentCalibrationStep < 0) calibrationData.isCalibrationActive = false;
            }
            LastSampleAccepted = true;
            LastCalibrationMessage = Laboratory != null ? Laboratory.Message : "Точка записана";
        }
        #endregion

        #region Results View
        public void EnterResultsMode()
        {
            isInResultsMode = true;
            GenerateResultsPages();
            currentResultPage = 0;
        }

        public void ExitResultsMode()
        {
            isInResultsMode = false;
            resultPages.Clear();
            currentResultPage = 0;
        }

        private void ScrollResultsUp()
        {
            if (!isInResultsMode || resultPages.Count == 0) return;
            currentResultPage = (currentResultPage - 1 + resultPages.Count) % resultPages.Count;
        }

        private void ScrollResultsDown()
        {
            if (!isInResultsMode || resultPages.Count == 0) return;
            currentResultPage = (currentResultPage + 1) % resultPages.Count;
        }

        private void GenerateResultsPages()
        {
            resultPages.Clear();
            if (calibrationData == null || calibrationData.calibrationPoints == null || 
                calibrationData.calibrationPoints.Count == 0)
            {
                resultPages.Add("Нет результатов\nповерки");

                resultPages.Add("Запустите поверку\nи выполните все\nточки калибровки");
                return;
            }

            // Page 1: Header
            var sb1 = new StringBuilder();
            sb1.AppendLine("ПРОТОКОЛ ПОВЕРКИ");
            sb1.AppendLine(Laboratory != null ? "ЛР " + Laboratory.Definition.Number + " " + Laboratory.Definition.Instrument : $"Датчик: {calibrationData.testSensorType}");
            sb1.AppendLine($"Диапаз: {calibrationData.lowerLimit:0.##}..{calibrationData.upperLimit:0.##} {calibrationData.testSensorUnit}");
            sb1.AppendLine(Laboratory != null && Laboratory.Definition.Mechanical ? "Выход: стрелка" : $"Выход:  {calibrationData.outputSignal}");
            resultPages.Add(sb1.ToString());

            // Helper for table rows
            float span = calibrationData.upperLimit - calibrationData.lowerLimit;
            if (!(span > 0f)) { resultPages.Add("Неверный диапазон"); return; }
            
            // На физическом LCD каждая точка занимает собственную читаемую страницу.
            foreach (var p in calibrationData.calibrationPoints)
            {
                if (!p.forwardCompleted) continue;
                float gamma = p.forwardError / span * 100f;
                resultPages.Add($"[ПРЯМОЙ ХОД]\nЗад: {p.targetPressure:F1}\nЭт: {p.referenceValueForward:F2}\nПД: {p.testValueForward:F2}\nПогр: {gamma:F2}%");
            }
            bool hasBackward = calibrationData.calibrationPoints.Exists(p => p.backwardCompleted);
            for (int i = calibrationData.calibrationPoints.Count - 1; i >= 0; i--)
            {
                var p = calibrationData.calibrationPoints[i];
                if (!p.backwardCompleted) continue;
                float gamma = p.backwardError / span * 100f;
                resultPages.Add($"[ОБРАТНЫЙ ХОД]\nЗад: {p.targetPressure:F1}\nЭт: {p.referenceValueBackward:F2}\nПД: {p.testValueBackward:F2}\nПогр: {gamma:F2}%");
            }
            // Page 4: Final
            float maxGamma = 0f;
            foreach (var p in calibrationData.calibrationPoints)
            {
                if (p.forwardCompleted) maxGamma = Mathf.Max(maxGamma, Mathf.Abs(p.testValueForward - p.referenceValueForward));
                if (p.backwardCompleted) maxGamma = Mathf.Max(maxGamma, Mathf.Abs(p.testValueBackward - p.referenceValueBackward));
            }
            maxGamma = maxGamma / span * 100f;
            
            var sbFinal = new StringBuilder();
            sbFinal.AppendLine("[ИТОГ]");
            sbFinal.AppendLine($"Макс.Погр:  {maxGamma:F2}%");
            float accuracy = Laboratory != null ? Laboratory.Definition.Accuracy : defaultAccuracyClass;
            float maxVariation = 0;
            bool complete = true;
            foreach (var point in calibrationData.calibrationPoints)
            {
                complete &= point.forwardCompleted && point.backwardCompleted;
                if (point.backwardCompleted) maxVariation = Mathf.Max(maxVariation, point.variation);
            }
            complete &= Laboratory == null || Laboratory.Complete;
            sbFinal.AppendLine($"Макс.вар: {maxVariation:F2}%");
            sbFinal.AppendLine($"Допуск: {accuracy:0.##}%");
            sbFinal.AppendLine("-----------------------");
            sbFinal.AppendLine(Laboratory != null && Laboratory.Mode == global::Laboratory.LabMode.Assessment && !Laboratory.ShutdownCompleted ?
                "Заключение: студент" : !complete ? "НЕ ЗАВЕРШЕНО" : Mathf.Max(maxGamma, maxVariation) <= accuracy ? "РЕЗУЛЬТАТ: ГОДЕН" : "РЕЗУЛЬТАТ: НЕ ГОДЕН");
            resultPages.Add(sbFinal.ToString());
        }
        #endregion

        #region Archive Management
        public void AddToArchive(string title, string desc, string fullData)
        {
            if (archiveRecords.Count >= 1000) { mainController?.ShowMessage("Архив заполнен\nУдалите кадры", 2f); return; }
            if (archiveRecords.Count >= 1000) { mainController?.ShowMessage("Архив заполнен", 2f); return; }
            archiveRecords.Add(new ArchiveRecord
            {
                id = nextRecordId++,
                timestamp = GetDeviceTime(),
                title = title,
                description = desc,
                fullData = "Объект: " + settings.archiveObject + "\nЗав. №: " + settings.sensorSerial + "\nТсреды: " + settings.ambientTemperature + " °C\n" + fullData
            });
            SaveDeviceState();
        }
        public void ClearArchive() { archiveRecords.Clear(); nextRecordId = 1; SaveDeviceState(); }
        #endregion

        #region Data Structures
        [System.Serializable]
        public class EmulationData
        {
            public string sensorType = "Pt100";
            public string pt100Type = "IEC385";
            public float emulatedValue = 0f;
            public string unit = "°C";
        }

        public EmulationData emulationData = new EmulationData();
        [System.Serializable]
        public class DeviceSettings
        {
            public int archivePeriod = 0, sensorSerial = 0, ambientTemperature = 0;
            public string archiveObject = "ОБСТ_0";
            public int averaging = 10;
            public int precision = 3;
            public bool relayTest = false;
            public bool soundEnabled = true;
            public int contrast = 100;
            public bool autoOff = true;
            public TimeSpan timeOffset = TimeSpan.Zero;
        }

        [System.Serializable]
        public class CalibrationData
        {
            public string testSensorType = "Электронный ПД";
            public string refSensorUnit = "МПа";
            public string testSensorUnit = "кгс/см²";
            public string outputSignal = "4-20 мА";
            public float lowerLimit = 0f;
            public float upperLimit = 6f;
            public List<CalibrationPoint> calibrationPoints = new List<CalibrationPoint>();
            public bool isCalibrationActive = false;
            public int currentCalibrationStep = 0;

            public void ResetCalibration()
            {
                calibrationPoints.Clear();
                isCalibrationActive = false;
                currentCalibrationStep = 0;
            }
        }

        [System.Serializable]
        public class CalibrationPoint
        {
            public float targetPressure;
            public float referenceValueForward, testValueForward, forwardError;
            public float referenceValueBackward, testValueBackward, backwardError;
            public bool forwardCompleted, backwardCompleted;
            public float variation, relativeError;
        }

        [System.Serializable]
        public class ArchiveRecord
        {
            public int id;
            public DateTime timestamp;
            public string title;
            public string description;
            public string fullData;
        }

        [System.Serializable]
        public class MenuNode
        {
            public string id;
            public string displayName;
            public Action onSelect;
            public MenuNode parent;
            public MenuNode firstChild; // Linked List structure
            public MenuNode nextSibling;
            public MenuNode selectedChild;
            public int childCount = 0;
            public bool isSelectable = true;

            public MenuNode(string id, string displayName = null)
            {
                this.id = id;
                this.displayName = displayName ?? id;
            }

            public void AddChild(MenuNode child)
            {
                child.parent = this;
                if (firstChild == null)
                {
                    firstChild = child;
                    selectedChild = child;
                }
                else
                {
                    MenuNode current = firstChild;
                    while (current.nextSibling != null) current = current.nextSibling;
                    current.nextSibling = child;
                }
                childCount++;
            }

            public MenuNode[] GetChildren()
            {
                if (childCount == 0) return new MenuNode[0];
                var list = new List<MenuNode>();
                var current = firstChild;
                while (current != null) { list.Add(current); current = current.nextSibling; }
                return list.ToArray();
            }
        }
        #endregion
        #region Additional device functions

        [Serializable] private sealed class SavedRecord
        {
            public int id;
            public string timestamp, title, description, fullData;
        }
        [Serializable] private sealed class SavedDevice
        {
            public int version = 1;
            public DeviceSettings settings;
            public long clockTicks;
            public List<SavedRecord> records = new List<SavedRecord>();
            public List<Hotkey> hotkeys = new List<Hotkey>();
        }
        [Serializable] private sealed class Hotkey
        {
            public int digit;
            public bool measurement;
            public string unit;
            public CalibrationData configuration;
        }
        private List<Hotkey> _hotkeys = new List<Hotkey>();
        private bool IsDiagnosticRun => Array.IndexOf(Environment.GetCommandLineArgs(), "--lab-acceptance") >= 0;
        private string DevicePath => Path.Combine(Application.persistentDataPath, "IksuDevice.json");

        public void SaveDeviceState()
        {
            if (!Application.isPlaying || IsDiagnosticRun) return;
            var data = new SavedDevice { settings = settings, clockTicks = settings.timeOffset.Ticks, hotkeys = _hotkeys };
            foreach (var item in archiveRecords) data.records.Add(new SavedRecord { id = item.id, timestamp = item.timestamp.ToString("O"), title = item.title, description = item.description, fullData = item.fullData });
            try
            {
                string temp = DevicePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data));
                if (File.Exists(DevicePath)) File.Replace(temp, DevicePath, DevicePath + ".bak"); else File.Move(temp, DevicePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { Debug.LogWarning("Архив ИКСУ не сохранён: " + ex.Message); }
        }

        private void LoadDeviceState()
        {
            if (!Application.isPlaying || IsDiagnosticRun || !File.Exists(DevicePath)) return;
            try
            {
                if (new FileInfo(DevicePath).Length > 8000000) throw new InvalidDataException("Некорректный размер архива");
                var data = JsonUtility.FromJson<SavedDevice>(File.ReadAllText(DevicePath));
                if (data == null || data.version != 1 || data.settings == null || data.records == null || data.records.Count > 1000) throw new InvalidDataException("Повреждён архив");
                var restored = new List<ArchiveRecord>();
                foreach (var row in data.records)
                {
                    if (row == null || !DateTime.TryParse(row.timestamp, null, System.Globalization.DateTimeStyles.RoundtripKind, out var date)) throw new InvalidDataException("Повреждена дата кадра");
                    restored.Add(new ArchiveRecord { id = row.id, timestamp = date, title = row.title, description = row.description, fullData = row.fullData });
                }
                settings = data.settings;
                settings.averaging = Mathf.Clamp(settings.averaging, 1, 100); settings.precision = Mathf.Clamp(settings.precision, 0, 4);
                settings.archivePeriod = Mathf.Clamp(settings.archivePeriod, 0, 255); settings.contrast = Mathf.Clamp(settings.contrast, 0, 100);
                settings.sensorSerial = Mathf.Clamp(settings.sensorSerial, 0, 65535); settings.ambientTemperature = Mathf.Clamp(settings.ambientTemperature, -128, 127);
                settings.timeOffset = TimeSpan.FromTicks(data.clockTicks);
                archiveRecords.Clear(); archiveRecords.AddRange(restored); nextRecordId = 1;
                foreach (var row in restored) nextRecordId = Math.Max(nextRecordId, row.id + 1);
                _hotkeys = data.hotkeys ?? new List<Hotkey>();
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            { Debug.LogWarning("Архив ИКСУ не прочитан; исходный файл сохранён: " + ex.Message); }
        }

        public void RestoreDeviceSettings(DeviceSettings saved, long clockTicks)
        {
            if (saved == null) return;
            settings = JsonUtility.FromJson<DeviceSettings>(JsonUtility.ToJson(saved));
            settings.timeOffset = TimeSpan.FromTicks(clockTicks);
        }

        public void AssignHotkey(int digit, bool measurement, string unit = "МПа")
        {
            if (digit < 1 || digit > 6) return;
            _hotkeys.RemoveAll(key => key.digit == digit);
            _hotkeys.Add(new Hotkey { digit = digit, measurement = measurement, unit = unit, configuration = JsonUtility.FromJson<CalibrationData>(JsonUtility.ToJson(calibrationData)) });
            SaveDeviceState();
        }

        public bool InvokeHotkey(int digit)
        {
            var key = _hotkeys.Find(item => item != null && item.digit == digit);
            if (key == null) return false;
            if (key.measurement) { mainController?.StartPressureMeasurement(); mainController?.RestoreMeasurementUnit(key.unit); }
            else
            {
                if (key.configuration == null) return false;
                // Текущие точки лабораторной не заменяются содержимым горячей кнопки.
                calibrationData.testSensorType = key.configuration.testSensorType;
                calibrationData.refSensorUnit = key.configuration.refSensorUnit;
                calibrationData.testSensorUnit = key.configuration.testSensorUnit;
                calibrationData.outputSignal = key.configuration.outputSignal;
                calibrationData.lowerLimit = key.configuration.lowerLimit; calibrationData.upperLimit = key.configuration.upperLimit;
                PressureVerificationConfigured = true; mainController?.EnterPressureVerification();
            }
            return true;
        }
        #endregion

    }
}



