using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace IKCSU260.Menu
{
    public class MenuSystem : MonoBehaviour
    {
        [Header("Settings")]
        [Tooltip("Класс точности поверяемого датчика (например, 0.5 или 1.0)")]
        [SerializeField] private float defaultAccuracyClass = 0.5f;
    
        // Внутри IKCSU260MenuSystem
        private DeviceSettings settings = new DeviceSettings();
        public DeviceSettings GetSettings() { return settings; }

        // Получение времени с учетом "настройки"
        public DateTime GetDeviceTime() { return DateTime.Now + settings.timeOffset; }
    
        [System.Serializable]
        public class DeviceSettings
        {
            public int averaging = 10;
            public int precision = 3;
            public bool relayTest = false;
            public bool soundEnabled = true;
            public int contrast = 100; // 0..100
            public bool autoOff = true;
            // Время и дата системные, но можно хранить смещение (offset), если нужно менять.
            // Для простоты будем менять системное время (в симуляции просто храним shift).
            public TimeSpan timeOffset = TimeSpan.Zero; 
        }
    
        // Класс узла двусвязного списка для меню
        [System.Serializable]
        public class MenuNode
        {
            public string id;
            public string displayName;
            public Action onSelect;
            public MenuNode parent;          // Родительский узел
            public MenuNode firstChild;      // Первый дочерний узел
            public MenuNode lastChild;       // Последний дочерний узел
            public MenuNode prevSibling;     // Предыдущий соседний узел
            public MenuNode nextSibling;     // Следующий соседний узел
            public MenuNode selectedChild;   // Выбранный дочерний узел
            public int childCount = 0;
            public bool isSelectable = true;
            public object data;
        
            public MenuNode(string id, string displayName = null)
            {
                this.id = id;
                this.displayName = displayName ?? id;
            }
        
            // Добавление дочернего узла
            public void AddChild(MenuNode child)
            {
                child.parent = this;
            
                if (firstChild == null)
                {
                    // Первый дочерний элемент
                    firstChild = child;
                    lastChild = child;
                    selectedChild = child;
                }
                else
                {
                    // Добавляем в конец списка
                    lastChild.nextSibling = child;
                    child.prevSibling = lastChild;
                    lastChild = child;
                }
            
                childCount++;
            }
        
            // Получение массива дочерних элементов
            public MenuNode[] GetChildren()
            {
                if (childCount == 0) return new MenuNode[0];
            
                MenuNode[] children = new MenuNode[childCount];
                MenuNode current = firstChild;
                int index = 0;
            
                while (current != null)
                {
                    children[index++] = current;
                    current = current.nextSibling;
                }
            
                return children;
            }
        }
    
        [Header("Меню настроек")]
        public List<MenuNode> mainMenuItems;
    
        // Данные для поверки
        private CalibrationData calibrationData;
    
        // Текущий узел и состояние
        private MenuNode rootNode;
        private MenuNode currentNode;
    
        // Режим просмотра результатов
        private bool isInResultsMode = false;
        private List<string> resultPages = new List<string>();
        private int currentResultPage = 0;
    
        // Для скроллинга меню
        private int menuScrollOffset = 0;
        private const int MAX_VISIBLE_ITEMS = 4; // Максимум видимых пунктов на экране
    
        // Структура для данных калибровки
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
            public float referenceValueForward;
            public float testValueForward;
            public float referenceValueBackward;
            public float testValueBackward;
            public bool forwardCompleted = false;
            public bool backwardCompleted = false;
        
            public float forwardError;
            public float backwardError;
            public float variation;
            public float relativeError;
        }
    
        public void Initialize()
        {
            calibrationData = new CalibrationData();
            CreateMenuStructure();
            ResetToMainMenu();
        }
    
        private void CreateMenuStructure()
        {
            // Создаем корневой узел
            rootNode = new MenuNode("Главное меню", "Главное меню");

            // Создаем основные пункты главного меню
            var measurement = new MenuNode("Измерение", "Измерение");
            var emulation = new MenuNode("Эмуляция", "Эмуляция");
            var calibration = new MenuNode("Поверка ПД", "Поверка ПД");
            var setup = new MenuNode("Настройки", "Настройки");
            var archive = new MenuNode("Архив", "Архив");
            var service = new MenuNode("Сервис", "Сервис");

            rootNode.AddChild(measurement);
            rootNode.AddChild(emulation);
            rootNode.AddChild(calibration);
            rootNode.AddChild(setup);
            rootNode.AddChild(archive);
            rootNode.AddChild(service);

            // --- Подменю ИЗМЕРЕНИЕ ---
            var tcMeasurement = new MenuNode("ТС измерение", "ТС измерение");
            var tpMeasurement = new MenuNode("ТП измерение", "ТП измерение");
            var maMeasurement = new MenuNode("мА измерение", "мА измерение");
            var mvMeasurement = new MenuNode("мВ измерение", "мВ измерение");
            var omMeasurement = new MenuNode("Ом измерение", "Ом измерение");
            var pressureMeasurementNode = new MenuNode("Давление", "Давление");
        
            // При выборе "Давление" просто логируем, переход делает контроллер
            pressureMeasurementNode.onSelect = () => 
            {
                // Ищем контроллер на сцене и просим его запустить режим измерения
                var controller = FindObjectOfType<MainController.MainController>();
                if (controller != null)
                {
                    controller.StartPressureMeasurement();
                }
                else
                {
                    Debug.LogError("IKCSU260_MainController не найден!");
                }
            };

            measurement.AddChild(tcMeasurement);
            measurement.AddChild(tpMeasurement);
            measurement.AddChild(maMeasurement);
            measurement.AddChild(mvMeasurement);
            measurement.AddChild(omMeasurement);
            measurement.AddChild(pressureMeasurementNode);


            // --- Подменю ПОВЕРКА ПД ---
        
            // 1. Тип датчика
            var testSensorType = new MenuNode("Тип датчика", "Поверяемый датчик");
            var electronicSensor = new MenuNode("Электронный ПД", "Электронный ПД");
            electronicSensor.onSelect = () => { calibrationData.testSensorType = "Электронный ПД"; };
            var mechanicalSensor = new MenuNode("Механический ПД", "Механический ПД");
            mechanicalSensor.onSelect = () => { calibrationData.testSensorType = "Механический ПД"; };
            testSensorType.AddChild(electronicSensor);
            testSensorType.AddChild(mechanicalSensor);

            // 2. Эталонный датчик (Единицы измерения ИКСУ)
            var refSensorUnits = new MenuNode("Эталонный датчик", "Эталонный датчик");

            var refMPa = new MenuNode("МПа", "МПа");
            refMPa.onSelect = () => {
                calibrationData.refSensorUnit = "МПа";
            };

            var refKgfCm2 = new MenuNode("кгс/см²", "кгс/см²");
            refKgfCm2.onSelect = () => {
                calibrationData.refSensorUnit = "кгс/см²";
            };

            var refPsi = new MenuNode("psi", "psi");
            refPsi.onSelect = () => {
                calibrationData.refSensorUnit = "psi";
            };

            var refBar = new MenuNode("bar", "bar");
            refBar.onSelect = () => {
                calibrationData.refSensorUnit = "bar";
            };

            refSensorUnits.AddChild(refMPa);
            refSensorUnits.AddChild(refKgfCm2);
            refSensorUnits.AddChild(refPsi);
            refSensorUnits.AddChild(refBar);


            // 3. Единицы поверяемого (только для расчетов и отображения задания)
            var testSensorUnits = new MenuNode("Единицы поверяемого", "Единицы поверяемого");

            var testKgfCm2 = new MenuNode("кгс/см²", "кгс/см²");
            testKgfCm2.onSelect = () => { calibrationData.testSensorUnit = "кгс/см²"; };

            var testMPa = new MenuNode("МПа", "МПа");
            testMPa.onSelect = () => { calibrationData.testSensorUnit = "МПа"; };

            var testBar = new MenuNode("bar", "bar");
            testBar.onSelect = () => { calibrationData.testSensorUnit = "bar"; };

            var testPsi = new MenuNode("psi", "psi");
            testPsi.onSelect = () => { calibrationData.testSensorUnit = "psi"; };

            testSensorUnits.AddChild(testKgfCm2);
            testSensorUnits.AddChild(testMPa);
            testSensorUnits.AddChild(testBar);
            testSensorUnits.AddChild(testPsi);


            // 4. Выходной сигнал
            var outputSignal = new MenuNode("Выходной сигнал", "Выходной сигнал");
        
            var signal4_20mA = new MenuNode("4-20 мА", "4-20 мА");
            signal4_20mA.onSelect = () => { calibrationData.outputSignal = "4-20 мА"; };
        
            var signal0_20mA = new MenuNode("0-20 мА", "0-20 мА");
            signal0_20mA.onSelect = () => { calibrationData.outputSignal = "0-20 мА"; };
        
            var signal0_5mA = new MenuNode("0-5 мА", "0-5 мА");
            signal0_5mA.onSelect = () => { calibrationData.outputSignal = "0-5 мА"; };

            var signal0_10V = new MenuNode("0-10 В", "0-10 В");
            signal0_10V.onSelect = () => { calibrationData.outputSignal = "0-10 В"; };

            outputSignal.AddChild(signal4_20mA);
            outputSignal.AddChild(signal0_20mA);
            outputSignal.AddChild(signal0_5mA);
            outputSignal.AddChild(signal0_10V);


            // 5. Пределы диапазона
            var rangeSetup = new MenuNode("Пределы диапазона", "Пределы диапазона");
            // Логика перехода в режим ввода пределов обрабатывается в MainController


            // 6. Начать поверку
            var startCalibration = new MenuNode("Начать поверку", "Начать поверку");
            // Вызов StartCalibrationProcess идет через MainController


            // 7. Результаты
            var viewResults = new MenuNode("Результаты", "Результаты поверки");
            viewResults.onSelect = () => EnterResultsMode();


            // Собираем меню Поверка
            calibration.AddChild(testSensorType);
            calibration.AddChild(refSensorUnits);
            calibration.AddChild(testSensorUnits);
            calibration.AddChild(outputSignal);
            calibration.AddChild(rangeSetup);
            calibration.AddChild(startCalibration);
            calibration.AddChild(viewResults);
        
            // ----------------------------------------------------------------
            // МЕНЮ "НАСТРОЙКИ"
            // ----------------------------------------------------------------

            // Блок SETUP в CreateMenuStructure
            var mainCtrl = FindObjectOfType<MainController.MainController>(); // Получаем ссылку

            // 1. Усреднение
            var setupAverage = new MenuNode("Average", "Усреднение");
            setupAverage.onSelect = () => mainCtrl.EnterSetupAverage();

            // 2. Точность
            var setupPrecision = new MenuNode("Precision", "Точность");
            setupPrecision.onSelect = () => mainCtrl.EnterSetupPrecision();

            // 3. Тест реле
            var setupRelayTest = new MenuNode("RelayTest", "Тест реле");
            var relayOn  = new MenuNode("RelayOn",  "Включить");
            relayOn.onSelect = () => { settings.relayTest = true; mainCtrl.ShowMessage("Тест реле:\nВКЛЮЧЕН", 1.5f); };
            var relayOff = new MenuNode("RelayOff", "Выключить");
            relayOff.onSelect = () => { settings.relayTest = false; mainCtrl.ShowMessage("Тест реле:\nВЫКЛЮЧЕН", 1.5f); };
            setupRelayTest.AddChild(relayOn);
            setupRelayTest.AddChild(relayOff);

            // 4. Время
            var setupTime = new MenuNode("Time", "Время");
            setupTime.onSelect = () => mainCtrl.EnterSetupTime();

            // 5. Дата
            var setupDate = new MenuNode("Date", "Дата");
            setupDate.onSelect = () => mainCtrl.EnterSetupDate();

            // 6. Звук
            var setupSound = new MenuNode("Sound", "Звук");
            var soundOn  = new MenuNode("SoundOn",  "Включить");
            soundOn.onSelect = () => { settings.soundEnabled = true; mainCtrl.ShowMessage("Звук:\nВКЛЮЧЕН", 1.5f); };
            var soundOff = new MenuNode("SoundOff", "Выключить");
            soundOff.onSelect = () => { settings.soundEnabled = false; mainCtrl.ShowMessage("Звук:\nВЫКЛЮЧЕН", 1.5f); };
            setupSound.AddChild(soundOn);
            setupSound.AddChild(soundOff);

            // 7. Контраст
            var setupContrast = new MenuNode("Contrast", "Контраст");
            setupContrast.onSelect = () => mainCtrl.EnterSetupContrast();

            // 8. Автовыкл
            var setupAutoOff = new MenuNode("AutoOff", "Автовыкл.");
            var autoOn  = new MenuNode("AutoOn",  "Включить");
            autoOn.onSelect = () => { settings.autoOff = true; mainCtrl.ShowMessage("Автовыкл:\nВКЛЮЧЕНО", 1.5f); };
            var autoOffNode = new MenuNode("AutoOff", "Выключить");
            autoOffNode.onSelect = () => { settings.autoOff = false; mainCtrl.ShowMessage("Автовыкл:\nВЫКЛЮЧЕНО", 1.5f); };
            setupAutoOff.AddChild(autoOn);
            setupAutoOff.AddChild(autoOffNode);

            // 9. О приборе
            var setupInfo = new MenuNode("Info", "О приборе");
            setupInfo.onSelect = () => mainCtrl.EnterInfoView();

            setup.AddChild(setupAverage);
            setup.AddChild(setupPrecision);
            setup.AddChild(setupRelayTest);
            setup.AddChild(setupTime);
            setup.AddChild(setupDate);
            setup.AddChild(setupSound);
            setup.AddChild(setupContrast);
            setup.AddChild(setupAutoOff);
            setup.AddChild(setupInfo);
        
            // ----------------------------------------------------------------
            // МЕНЮ "АРХИВ"
            // ----------------------------------------------------------------
            var archiveView = new MenuNode("ArchiveView", "Просмотр");
            archiveView.onSelect = () => 
            {
                // Переход в режим списка архива
                FindObjectOfType<MainController.MainController>().EnterArchiveList();
            };

            var archiveClear = new MenuNode("ArchiveClear", "Стереть все");
            archiveClear.onSelect = () =>
            {
                ClearArchive();
                FindObjectOfType<MainController.MainController>().ShowMessage("Архив очищен", 2.0f);
            };

            archive.AddChild(archiveView);
            archive.AddChild(archiveClear);
        }
    
        // Навигация по меню
        public void NavigateUp()
        {
            if (isInResultsMode)
            {
                ScrollResultsUp();
                return;
            }
        
            if (currentNode == null || currentNode.childCount == 0) return;
        
            // Перемещаем выделение на предыдущий дочерний элемент
            MenuNode[] children = currentNode.GetChildren();
            int selectedIndex = GetCurrentSelectedIndex();
            selectedIndex = (selectedIndex - 1 + children.Length) % children.Length;
            currentNode.selectedChild = children[selectedIndex];
        
            // Корректируем скролл
            AdjustMenuScroll(selectedIndex);
        }
    
        public void NavigateDown()
        {
            if (isInResultsMode)
            {
                ScrollResultsDown();
                return;
            }
        
            if (currentNode == null || currentNode.childCount == 0) return;
        
            // Перемещаем выделение на следующий дочерний элемент
            MenuNode[] children = currentNode.GetChildren();
            int selectedIndex = GetCurrentSelectedIndex();
            selectedIndex = (selectedIndex + 1) % children.Length;
            currentNode.selectedChild = children[selectedIndex];
        
            // Корректируем скролл
            AdjustMenuScroll(selectedIndex);
        }
    
        public bool SelectCurrentItem()
        {
            // В results-mode Enter НЕ должен мешать листанию.
            // Поэтому просто ничего не делаем (листайте ↑↓, выходите Esc).
            if (isInResultsMode)
                return false;

            if (currentNode == null || currentNode.selectedChild == null || !currentNode.selectedChild.isSelectable)
                return false;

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
        
            // Возвращаемся к родительскому узлу, если он есть
            if (currentNode != null && currentNode.parent != null)
            {
                currentNode = currentNode.parent;
                menuScrollOffset = 0; // Сбрасываем скролл при возврате
                return true;
            }
        
            // Если нет родителя, возвращаемся в корень
            if (currentNode != rootNode)
            {
                currentNode = rootNode;
                menuScrollOffset = 0;
                return true;
            }
        
            return false;
        }
    
        public string GetCurrentDisplayText()
        {
            if (isInResultsMode)
            {
                if (resultPages.Count == 0)
                    return "Нет данных\n\nEsc - выход";

                return resultPages[currentResultPage];
            }

            if (currentNode == null) return "";

            StringBuilder menuBuilder = new StringBuilder();

            if (currentNode.id == "Поверка ПД" && currentNode.parent == rootNode)
            {
                menuBuilder.AppendLine("ПОВЕРКА ПРЕОБРАЗОВАТЕЛЯ");
                menuBuilder.AppendLine("ДАВЛЕНИЯ");
            }
            else
            {
                menuBuilder.AppendLine(currentNode.displayName);
            }

            menuBuilder.AppendLine();

            MenuNode[] children = currentNode.GetChildren();
            if (children.Length == 0)
            {
                menuBuilder.AppendLine("Нет доступных пунктов");
                return menuBuilder.ToString();
            }

            int startIndex = menuScrollOffset;
            int endIndex = Mathf.Min(startIndex + MAX_VISIBLE_ITEMS, children.Length);

            for (int i = startIndex; i < endIndex; i++)
            {
                var child = children[i];
                string prefix = (child == currentNode.selectedChild) ? "> " : "  ";
                menuBuilder.AppendLine(prefix + GetShortDisplayName(child));
            }

            return menuBuilder.ToString();
        }
    
        public string GetIndicatorText()
        {
            if (isInResultsMode)
            {
                if (resultPages.Count == 0) return "";
                return $"Стр. {currentResultPage + 1}/{resultPages.Count}";
            }

            if (currentNode == null) return "";

            int total = currentNode.childCount;
            if (total <= 0) return "";

            int selected = GetCurrentSelectedIndex() + 1;

            bool canScrollUp = menuScrollOffset > 0;
            bool canScrollDown = (menuScrollOffset + MAX_VISIBLE_ITEMS) < total;

            string arrows = (canScrollUp ? "↑" : "") + (canScrollDown ? "↓" : "");
            return string.IsNullOrEmpty(arrows) ? $"{selected}/{total}" : $"{selected}/{total} {arrows}";
        }
    
        private string GetShortDisplayName(MenuNode node)
        {
            switch (node.id)
            {
                case "Тип датчика": return "Тип датчика";
                case "Эталонный датчик": return "Единицы эталона";
                case "Единицы поверяемого": return "Единицы ПД";
                case "Выходной сигнал": return "Вых. сигнал";
                case "Пределы диапазона": return "Пределы";
                case "Начать поверку": return "Начать";
                case "Результаты": return "Результаты";
                default: return node.displayName;
            }
        }
    
        // Метод для получения индекса выбранного элемента
        public int GetCurrentSelectedIndex()
        {
            if (currentNode == null || currentNode.selectedChild == null) return 0;
        
            MenuNode[] children = currentNode.GetChildren();
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] == currentNode.selectedChild)
                    return i;
            }
            return 0;
        }
    
        // Метод для корректировки скролла
        private void AdjustMenuScroll(int selectedIndex)
        {
            if (currentNode.childCount <= MAX_VISIBLE_ITEMS)
            {
                menuScrollOffset = 0;
                return;
            }
        
            if (selectedIndex < menuScrollOffset)
            {
                menuScrollOffset = selectedIndex;
            }
            else if (selectedIndex >= menuScrollOffset + MAX_VISIBLE_ITEMS)
            {
                menuScrollOffset = selectedIndex - MAX_VISIBLE_ITEMS + 1;
            }
        }
    
        // Методы для работы с результатами
        public void EnterResultsMode()
        {
            isInResultsMode = true;
            GenerateResultsPages();
            currentResultPage = 0;
        
            Debug.Log($"Вход в режим результатов. Страниц: {resultPages.Count}");
        }
    
        public void ExitResultsMode()
        {
            isInResultsMode = false;
            resultPages.Clear();
            currentResultPage = 0;
        
            Debug.Log("Выход из режима результатов");
        }
    
        private void GenerateResultsPages()
        {
            if (calibrationData == null) return;

            resultPages.Clear();

            // Если данных нет
            if (calibrationData.calibrationPoints == null || calibrationData.calibrationPoints.Count == 0)
            {
                resultPages.Add("Нет данных поверки");
                return;
            }

            // --- Страница 1: Шапка ---
            StringBuilder page1 = new StringBuilder();
            page1.AppendLine("ПРОТОКОЛ ПОВЕРКИ 1/4");
            page1.AppendLine($"Датчик: {calibrationData.testSensorType}"); // Например, АИР-10
            page1.AppendLine($"Диапаз: {calibrationData.lowerLimit:0.##}..{calibrationData.upperLimit:0.##} {calibrationData.testSensorUnit}");
            page1.AppendLine($"Выход:  {calibrationData.outputSignal}"); // 4-20 мА

            // Проверка, есть ли хоть одна записанная точка
            bool hasData = false;
            foreach (var p in calibrationData.calibrationPoints) 
                if (p.forwardCompleted) { hasData = true; break; }

            if (!hasData)
            {
                page1.AppendLine("\nНет записанных точек");
                resultPages.Add(page1.ToString());
                return;
            }
            resultPages.Add(page1.ToString());

            // Расчет диапазона (Span) для формулы приведенной погрешности
            float span = Mathf.Abs(calibrationData.upperLimit - calibrationData.lowerLimit);
            if (span < 0.00001f) span = 1f; // Защита от деления на 0

            // --- Страница 2: Прямой ход ---
            StringBuilder page2 = new StringBuilder();
            page2.AppendLine("[ПРЯМОЙ ХОД] 2/4");
            // Заголовки: Зад(Target) Ref(Etalon) Test(Measured) Err(Gamma)
            page2.AppendLine("Зад   Этал  Тест  Погр%");
            page2.AppendLine("-----------------------");

            foreach (var point in calibrationData.calibrationPoints)
            {
                if (point.forwardCompleted)
                {
                    // Формула: (P_test - P_ref) / Span * 100%
                    float diff = point.testValueForward - point.referenceValueForward;
                    float gamma = (diff / span) * 100f;

                    // Форматирование:
                    // {0,5:F1} - выравнивание на 5 символов, 1 знак после запятой
                    page2.AppendLine($"{point.targetPressure,4:F1} {point.referenceValueForward,5:F2} {point.testValueForward,5:F2} {gamma,5:F2}");
                }
            }
            resultPages.Add(page2.ToString());

            // --- Страница 3: Обратный ход ---
            bool hasBackward = false;
            foreach (var p in calibrationData.calibrationPoints) if (p.backwardCompleted) hasBackward = true;

            if (hasBackward)
            {
                StringBuilder page3 = new StringBuilder();
                page3.AppendLine("[ОБРАТНЫЙ ХОД] 3/4");
                page3.AppendLine("Зад   Этал  Тест  Погр%");
                page3.AppendLine("-----------------------");

                // Обратный ход выводим в обратном порядке (от Max к 0)
                for (int i = calibrationData.calibrationPoints.Count - 1; i >= 0; i--)
                {
                    var point = calibrationData.calibrationPoints[i];
                    if (point.backwardCompleted)
                    {
                        float diff = point.testValueBackward - point.referenceValueBackward;
                        float gamma = (diff / span) * 100f;
                        page3.AppendLine($"{point.targetPressure,4:F1} {point.referenceValueBackward,5:F2} {point.testValueBackward,5:F2} {gamma,5:F2}");
                    }
                }
                resultPages.Add(page3.ToString());
            }

            // --- Страница 4: Итоги ---
            float maxGamma = 0f;
            float maxVariation = 0f;

            // Поиск максимальной погрешности и вариации
            foreach (var p in calibrationData.calibrationPoints)
            {
                if (p.forwardCompleted)
                {
                    float g = Mathf.Abs(p.testValueForward - p.referenceValueForward) / span * 100f;
                    if (g > maxGamma) maxGamma = g;
                }
                if (p.backwardCompleted)
                {
                    float g = Mathf.Abs(p.testValueBackward - p.referenceValueBackward) / span * 100f;
                    if (g > maxGamma) maxGamma = g;
                
                    // Вариация (разница между прямым и обратным ходом в одной точке)
                    float varVal = Mathf.Abs(p.testValueForward - p.testValueBackward) / span * 100f;
                    if (varVal > maxVariation) maxVariation = varVal;
                }
            }

            float limit = defaultAccuracyClass; // Класс точности (можно вынести в настройки)
            bool isOk = maxGamma <= limit;

            StringBuilder pageFinal = new StringBuilder();
            pageFinal.AppendLine(hasBackward ? "[ИТОГ] 4/4" : "[ИТОГ] 3/3");
            pageFinal.AppendLine($"Макс.Погр:  {maxGamma:F2}%");
            if (hasBackward) pageFinal.AppendLine($"Вариация:   {maxVariation:F2}%");
            pageFinal.AppendLine($"Класс точн: {limit:F1}");
            pageFinal.AppendLine("-----------------------");
            pageFinal.AppendLine(isOk ? "РЕЗУЛЬТАТ: ГОДЕН" : "РЕЗУЛЬТАТ: БРАК");

            resultPages.Add(pageFinal.ToString());
        }
    
        public void ScrollResultsUp()
        {
            if (!isInResultsMode || resultPages.Count == 0) return;
        
            currentResultPage--;
            if (currentResultPage < 0)
                currentResultPage = resultPages.Count - 1;
        
            Debug.Log($"Прокрутка вверх. Страница {currentResultPage + 1}/{resultPages.Count}");
        }
    
        public void ScrollResultsDown()
        {
            if (!isInResultsMode || resultPages.Count == 0) return;
        
            currentResultPage++;
            if (currentResultPage >= resultPages.Count)
                currentResultPage = 0;
        
            Debug.Log($"Прокрутка вниз. Страница {currentResultPage + 1}/{resultPages.Count}");
        }
    
        public void ResetToMainMenu()
        {
            currentNode = rootNode;
            ExitResultsMode();
            menuScrollOffset = 0;
        }
    
        // Остальные методы
        public void StartCalibrationProcess()
        {
            calibrationData.ResetCalibration();
        
            // Создаем точки поверки для текущего диапазона
            float lower = calibrationData.lowerLimit;
            float upper = calibrationData.upperLimit;
            float range = upper - lower;
        
            // Создаем 7 равномерно распределенных точек
            for (int i = 0; i < 7; i++)
            {
                float pressure = lower + (range * i / 6f);
                calibrationData.calibrationPoints.Add(new CalibrationPoint 
                { 
                    targetPressure = pressure 
                });
            }
        
            calibrationData.isCalibrationActive = true;
            calibrationData.currentCalibrationStep = 0;
        
            Debug.Log($"Процесс поверки начат. Диапазон: {lower}-{upper}");
            Debug.Log($"Создано точек: {calibrationData.calibrationPoints.Count}");
        }
    
        // IKCSU260_MenuSystem.cs
        public void SetCalibrationValue(float referenceValue, float testValue)
        {
            if (!calibrationData.isCalibrationActive ||
                calibrationData.currentCalibrationStep >= calibrationData.calibrationPoints.Count)
                return;

            var currentPoint = calibrationData.calibrationPoints[calibrationData.currentCalibrationStep];

            float pressureRange = calibrationData.upperLimit - calibrationData.lowerLimit;
            if (pressureRange <= 0f) pressureRange = 1f;

            if (!currentPoint.forwardCompleted)
            {
                // Эталон и ПД в единицах поверяемого датчика
                currentPoint.referenceValueForward = referenceValue; // Pзад
                currentPoint.testValueForward      = testValue;      // Pизм
                currentPoint.forwardError          = testValue - referenceValue;
                currentPoint.forwardCompleted      = true;

                calibrationData.currentCalibrationStep++;
                if (calibrationData.currentCalibrationStep >= calibrationData.calibrationPoints.Count)
                {
                    calibrationData.currentCalibrationStep = calibrationData.calibrationPoints.Count - 1;
                    Debug.Log("Прямой ход завершен. Начинается обратный ход...");
                }
            }
            else if (!currentPoint.backwardCompleted)
            {
                currentPoint.referenceValueBackward = referenceValue;
                currentPoint.testValueBackward      = testValue;
                currentPoint.backwardError          = testValue - referenceValue;

                // Вариация и приведённая погрешность по диапазону ПД
                currentPoint.variation = Mathf.Abs(
                    currentPoint.testValueForward - currentPoint.testValueBackward
                ) / pressureRange * 100f;

                float maxError = Mathf.Max(
                    Mathf.Abs(currentPoint.forwardError),
                    Mathf.Abs(currentPoint.backwardError)
                );
                currentPoint.relativeError = maxError / pressureRange * 100f;

                currentPoint.backwardCompleted = true;

                calibrationData.currentCalibrationStep--;
                if (calibrationData.currentCalibrationStep < 0)
                {
                    calibrationData.isCalibrationActive = false;
                    Debug.Log("Поверка завершена!");
                }
            }
        }
    
        public void SetRangeLimits(float lower, float upper)
        {
            calibrationData.lowerLimit = lower;
            calibrationData.upperLimit = upper;
            Debug.Log($"Установлены пределы: {lower:F1} - {upper:F1} {calibrationData.testSensorUnit}");
        }
    
        public CalibrationData GetCalibrationData()
        {
            return calibrationData;
        }
    
        // Публичные свойства для доступа
        public MenuNode CurrentNode => currentNode;
        public MenuNode SelectedChild => currentNode?.selectedChild;
        public string GetSelectedItemId() => currentNode?.selectedChild?.id ?? "";
        public bool IsInResultsMode => isInResultsMode;
    
        // Дополнительные методы для MainController
        public int GetCurrentChildCount()
        {
            return currentNode?.childCount ?? 0;
        }
    
        public void ForceReset()
        {
            ResetToMainMenu();
        }
    
        [System.Serializable]
        public class ArchiveRecord
        {
            public int id;
            public DateTime timestamp;
            public string title; // Например, "Поверка ЭПД"
            public string description; // Краткие данные (P=..., I=...)
            public string fullData;    // Полный текст для просмотра
        }
    
        // Внутри класса IKCSU260MenuSystem

        private List<ArchiveRecord> archiveRecords = new List<ArchiveRecord>();
        private int nextRecordId = 1;

        public void AddToArchive(string title, string desc, string fullData)
        {
            var rec = new ArchiveRecord
            {
                id = nextRecordId++,
                timestamp = GetDeviceTime(), // Используем время прибора
                title = title,
                description = desc,
                fullData = fullData
            };
            archiveRecords.Add(rec);
        }

        public List<ArchiveRecord> GetArchiveRecords() { return archiveRecords; }

        public void ClearArchive()
        {
            archiveRecords.Clear();
            nextRecordId = 1;
        }

        public void DeleteRecord(int id)
        {
            archiveRecords.RemoveAll(r => r.id == id);
        }

        // Тестовые данные для отладки
        public void AddTestRecord()
        {
            AddToArchive("Тест", "P=0.5 МПа", "Тестовая запись архива\nДавление: 0.500 МПа\nТок: 12.00 мА\nСтатус: ОК");
        }

    }
}