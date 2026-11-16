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
        private const int MAX_VISIBLE_ITEMS = 3;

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
            var measurement = new MenuNode("measurement", "Измерения");
            var emulation = new MenuNode("emulation", "Эмуляция");
            var calibration = new MenuNode("calibration", "Поверка ПД");
            var setup = new MenuNode("setup", "Настройки");
            var archive = new MenuNode("archive", "Архив");
            var service = new MenuNode("service", "Сервис");

            rootNode.AddChild(measurement);
            rootNode.AddChild(emulation);
            rootNode.AddChild(calibration);
            rootNode.AddChild(setup);
            rootNode.AddChild(archive);
            rootNode.AddChild(service);

            CreateMeasurementMenu(measurement);
            CreateEmulationMenu(emulation);
            CreateCalibrationMenu(calibration);
            CreateSettingsMenu(setup);
            CreateArchiveMenu(archive);
        }
        #endregion

        #region Menu Construction Helpers
        private void CreateMeasurementMenu(MenuNode parent)
        {
            parent.AddChild(new MenuNode("ТС измерение"));
            parent.AddChild(new MenuNode("ТП измерение"));
            parent.AddChild(new MenuNode("мА измерение"));
            parent.AddChild(new MenuNode("мВ измерение"));
            parent.AddChild(new MenuNode("Ом измерение"));
            
            var pressureNode = new MenuNode("Давление");
            pressureNode.onSelect = () => 
            {
                var controller = FindObjectOfType<MainController.MainController>(true);
                if (controller) controller.StartPressureMeasurement();
                else Debug.LogError("MainController not found!");
            };
            parent.AddChild(pressureNode);
        }
        
        private void CreateEmulationMenu(MenuNode parent)
        {
            // 2.5.1 Выбор типа датчика
            var typeNode = new MenuNode("emul_type", "2.5.1 Тип датчика");
            AddActionNode(typeNode, "Pt100", () => { emulationData.sensorType = "Pt100"; emulationData.pt100Type = "IEC385"; });
            AddActionNode(typeNode, "IEC385", () => { emulationData.pt100Type = "IEC385"; });
            AddActionNode(typeNode, "J термопара", () => { emulationData.sensorType = "J"; });
            AddActionNode(typeNode, "K термопара", () => { emulationData.sensorType = "K"; });
            AddActionNode(typeNode, "S термопара", () => { emulationData.sensorType = "S"; });
            AddActionNode(typeNode, "L термопара", () => { emulationData.sensorType = "L"; });
            AddActionNode(typeNode, "N термопара", () => { emulationData.sensorType = "N"; });
            parent.AddChild(typeNode);

            // 2.5.2 Эмуляция Pt100/IEC385
            var pt100Node = new MenuNode("emul_pt100", "2.5.2 Pt100");
            AddActionNode(pt100Node, "50 Ом 1.428", () => mainController.EmulatePt100(50f, 1.428f));
            AddActionNode(pt100Node, "100 Ом 78.46", () => mainController.EmulatePt100(100f, 78.46f));
            AddActionNode(pt100Node, "32.01°C", () => mainController.EmulatePt100(32.01f, 7.437f));
            parent.AddChild(pt100Node);

            // 2.5.3 Эмуляция термопар
            var tcNode = new MenuNode("emul_tc", "2.5.3 Термопары");
            AddActionNode(tcNode, "J -210°C", () => mainController.EmulateThermocouple("J", -210f));
            AddActionNode(tcNode, "K 100°C", () => mainController.EmulateThermocouple("K", 100f));
            AddActionNode(tcNode, "L 200°C", () => mainController.EmulateThermocouple("L", 200f));
            parent.AddChild(tcNode);

            // 2.5.4 Эмуляция аналоговых сигналов
            var analogNode = new MenuNode("emul_analog", "2.5.4 Аналоговые");
            AddActionNode(analogNode, "0-5V", () => mainController.EmulateAnalog(0f, 5f, "V"));
            AddActionNode(analogNode, "4-20mA", () => mainController.EmulateAnalog(4f, 20f, "mA"));
            AddActionNode(analogNode, "Bar", () => mainController.EmulateAnalog(0f, 10f, "Bar"));
            AddActionNode(analogNode, "psi", () => mainController.EmulateAnalog(0f, 150f, "psi"));
            parent.AddChild(analogNode);
        }

        private void CreateCalibrationMenu(MenuNode parent)
        {
            var mc = FindObjectOfType<MainController.MainController>(true);
            if (!mc) return;
            
            var laboratoryNode = new MenuNode("laboratory", "Лабораторная работа");
            foreach (global::Laboratory.LabKind kind in Enum.GetValues(typeof(global::Laboratory.LabKind)))
            {
                var selected = kind;
                var definition = global::Laboratory.LabDefinition.Get(selected);
                AddActionNode(laboratoryNode, "lab_" + definition.Number, definition.Number + ". " + definition.Title, () =>
                {
                    var workbench = Workbench;
                    if (workbench != null) workbench.Select(selected);
                    else SelectLaboratory(selected, false);
                });
            }
            parent.AddChild(laboratoryNode);
            // 1. Тип датчика
            var typeNode = new MenuNode("Тип датчика", "Поверяемый датчик");
            AddActionNode(typeNode, "Электронный ПД", () => calibrationData.testSensorType = "Электронный ПД");
            AddActionNode(typeNode, "Механический ПД", () => calibrationData.testSensorType = "Механический ПД");
            parent.AddChild(typeNode);

            // 2. Единицы эталона
            var refUnitNode = new MenuNode("Эталонный датчик", "Эталонный датчик");
            AddActionNode(refUnitNode, "кПа", () => calibrationData.refSensorUnit = "кПа");
            AddActionNode(refUnitNode, "МПа", () => calibrationData.refSensorUnit = "МПа");
            AddActionNode(refUnitNode, "кгс/см²", () => calibrationData.refSensorUnit = "кгс/см²");
            AddActionNode(refUnitNode, "psi", () => calibrationData.refSensorUnit = "psi");
            AddActionNode(refUnitNode, "bar", () => calibrationData.refSensorUnit = "bar");
            parent.AddChild(refUnitNode);

            // 3. Единицы ПД
            var testUnitNode = new MenuNode("Единицы поверяемого");
            AddActionNode(testUnitNode, "кПа", () => calibrationData.testSensorUnit = "кПа");
            AddActionNode(testUnitNode, "кгс/см²", () => calibrationData.testSensorUnit = "кгс/см²");
            AddActionNode(testUnitNode, "МПа", () => calibrationData.testSensorUnit = "МПа");
            AddActionNode(testUnitNode, "bar", () => calibrationData.testSensorUnit = "bar");
            AddActionNode(testUnitNode, "psi", () => calibrationData.testSensorUnit = "psi");
            parent.AddChild(testUnitNode);

            // 4. Выходной сигнал
            var signalNode = new MenuNode("Выходной сигнал");
            AddActionNode(signalNode, "4-20 мА", () => calibrationData.outputSignal = "4-20 мА");
            AddActionNode(signalNode, "0-20 мА", () => calibrationData.outputSignal = "0-20 мА");
            AddActionNode(signalNode, "0-5 мА", () => calibrationData.outputSignal = "0-5 мА");

            parent.AddChild(signalNode);
            
            var rangeNode = new MenuNode("calib_range", "Пределы диапазона");
            rangeNode.onSelect = () => mc.EnterRangeSetupMode();
            parent.AddChild(rangeNode);
            
            var startNode = new MenuNode("calib_start", "Начать поверку");
            startNode.onSelect = () => mc.StartCalibration();
            parent.AddChild(startNode);
            
            var resultsNode = new MenuNode("calib_results", "Результаты");
            resultsNode.onSelect = () => {
                EnterResultsMode();
                
                var controller = FindObjectOfType<MainController.MainController>(true);
                if (controller != null)
                {
                    controller.RenderMenu();
                    controller.displayManager.UpdateStatus("1/3");
                }
    
                Debug.Log("Результаты открыты + перерисовка!");
            };
            parent.AddChild(resultsNode);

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

            var autoOffNode = new MenuNode("AutoOff", "Автовыкл.");
            AddActionNode(autoOffNode, "AutoOn", "Включить", () => { settings.autoOff = true; mc.ShowMessage("Автовыкл:\nВКЛЮЧЕНО", 1.5f); });
            AddActionNode(autoOffNode, "AutoOffVal", "Выключить", () => { settings.autoOff = false; mc.ShowMessage("Автовыкл:\nВЫКЛЮЧЕНО", 1.5f); });
            parent.AddChild(autoOffNode);

            AddActionNode(parent, "Info", "О приборе", mc.EnterInfoView);
        }

        private void CreateArchiveMenu(MenuNode parent)
        {
            var mc = FindObjectOfType<MainController.MainController>(true);
            AddActionNode(parent, "ArchiveView", "Просмотр", () => mc?.EnterArchiveList());
            AddActionNode(parent, "ArchiveClear", "Стереть все", () => 
            {
                ClearArchive();
                mc?.ShowMessage("Архив очищен", 2.0f);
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

            if (currentNode.selectedChild.childCount > 0)
            {
                currentNode = currentNode.selectedChild;
                menuScrollOffset = 0;
                return true;
            }

            currentNode.selectedChild.onSelect?.Invoke();
            return false;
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
                sb.AppendLine("");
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
                pt.variation = Mathf.Abs(pt.testValueForward - pt.testValueBackward) / range * 100f;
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
            sbFinal.AppendLine(!complete ? "НЕ ЗАВЕРШЕНО" : Mathf.Max(maxGamma, maxVariation) <= accuracy ? "РЕЗУЛЬТАТ: ГОДЕН" : "РЕЗУЛЬТАТ: НЕ ГОДЕН");
            resultPages.Add(sbFinal.ToString());
        }
        #endregion

        #region Archive Management
        public void AddToArchive(string title, string desc, string fullData)
        {
            archiveRecords.Add(new ArchiveRecord
            {
                id = nextRecordId++,
                timestamp = GetDeviceTime(),
                title = title,
                description = desc,
                fullData = fullData
            });
        }
        public void ClearArchive() { archiveRecords.Clear(); nextRecordId = 1; }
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
    }
}



