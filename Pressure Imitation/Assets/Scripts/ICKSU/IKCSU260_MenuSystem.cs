using UnityEngine;
using System;
using System.Collections.Generic;
using System.Text;

public class IKCSU260_MenuSystem : MonoBehaviour
{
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
        pressureMeasurementNode.onSelect = () => Debug.Log("Запуск измерения давления");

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
            // Сразу переключаем прибор
            var pm = FindObjectOfType<PressureMeasurement>();
            if (pm != null) pm.SetUnit("МПа");
        };

        var refKgfCm2 = new MenuNode("кгс/см²", "кгс/см²");
        refKgfCm2.onSelect = () => {
            calibrationData.refSensorUnit = "кгс/см²";
            var pm = FindObjectOfType<PressureMeasurement>();
            if (pm != null) pm.SetUnit("кгс/см²");
        };

        var refPsi = new MenuNode("psi", "psi");
        refPsi.onSelect = () => {
            calibrationData.refSensorUnit = "psi";
            var pm = FindObjectOfType<PressureMeasurement>();
            if (pm != null) pm.SetUnit("psi");
        };

        var refBar = new MenuNode("bar", "bar");
        refBar.onSelect = () => {
            calibrationData.refSensorUnit = "bar";
            var pm = FindObjectOfType<PressureMeasurement>();
            if (pm != null) pm.SetUnit("bar");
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
        resultPages.Clear();

        if (calibrationData.calibrationPoints == null || calibrationData.calibrationPoints.Count == 0)
        {
            resultPages.Add("Нет данных поверки\n\nПроведите поверку сначала");
            return;
        }

        // --- СТРАНИЦА 1: Общая информация ---
        StringBuilder page1 = new StringBuilder();
        page1.AppendLine("РЕЗУЛЬТАТЫ (1/4)");
        page1.AppendLine("================");
        page1.AppendLine($"Датчик: {calibrationData.testSensorType}");
        page1.AppendLine($"Диап: {calibrationData.lowerLimit:F1}..{calibrationData.upperLimit:F1} {calibrationData.testSensorUnit}");
        page1.AppendLine($"Выход: {calibrationData.outputSignal}");
        
        bool hasData = false;
        foreach (var p in calibrationData.calibrationPoints) {
            if (p.forwardCompleted) { hasData = true; break; }
        }
        
        if (!hasData) page1.AppendLine("\n(Нет измерений)");
        
        resultPages.Add(page1.ToString());

        // Если данных нет, дальше генерировать нет смысла
        if (!hasData) return;


        // --- СТРАНИЦА 2: Таблица Прямой ход (0 -> Max) ---
        StringBuilder page2 = new StringBuilder();
        page2.AppendLine("ПРЯМОЙ ХОД:");
        page2.AppendLine("Zad | Ref | Test");
        page2.AppendLine("----|-----|-----");

        foreach (var point in calibrationData.calibrationPoints)
        {
            if (point.forwardCompleted)
            {
                page2.AppendLine(
                    $"{point.targetPressure:F1} | " +
                    $"{point.referenceValueForward:F3} | " +
                    $"{point.testValueForward:F3}");
            }
        }
        resultPages.Add(page2.ToString());


        // --- СТРАНИЦА 3: Таблица Обратный ход (Max -> 0) ---
        bool hasBackward = false;
        foreach(var p in calibrationData.calibrationPoints) { if(p.backwardCompleted) hasBackward = true; }

        if (hasBackward)
        {
            StringBuilder page3 = new StringBuilder();
            page3.AppendLine("ОБРАТНЫЙ ХОД (3/4)");
            page3.AppendLine("Zad    Ref     Test");
            page3.AppendLine("-------------------");

            // Для обратного хода идем по списку В ОБРАТНОМ ПОРЯДКЕ (от последней точки к первой)
            // Чтобы таблица соответствовала процессу спуска давления
            for (int i = calibrationData.calibrationPoints.Count - 1; i >= 0; i--)
            {
                var point = calibrationData.calibrationPoints[i];
                if (point.backwardCompleted)
                {
                    page3.AppendLine($"{point.targetPressure:F1}   {point.referenceValueBackward:F2}    {point.testValueBackward:F2}");
                }
            }
            resultPages.Add(page3.ToString());
        }


        // --- СТРАНИЦА 4: Итоги и Погрешность ---
        float maxGamma = 0f;
        float range = Mathf.Abs(calibrationData.upperLimit - calibrationData.lowerLimit);
        if (range < 0.0001f) range = 1f;

        foreach (var point in calibrationData.calibrationPoints)
        {
            // Прямой ход
            if (point.forwardCompleted)
            {
                float refVal = (point.referenceValueForward != 0) ? point.referenceValueForward : point.targetPressure;
                float diff = Mathf.Abs(point.testValueForward - refVal);
                float gamma = (diff / range) * 100f;
                if (gamma > maxGamma) maxGamma = gamma;
            }
            
            // Обратный ход
            if (point.backwardCompleted)
            {
                float refVal = (point.referenceValueBackward != 0) ? point.referenceValueBackward : point.targetPressure;
                float diff = Mathf.Abs(point.testValueBackward - refVal);
                float gamma = (diff / range) * 100f;
                if (gamma > maxGamma) maxGamma = gamma;
            }
        }

        // Допуск 0.5% (стандарт)
        float tolerance = 0.5f; 
        bool isPassed = maxGamma <= tolerance;

        StringBuilder pageFinal = new StringBuilder();
        // Номер страницы зависит от того, был ли обратный ход
        pageFinal.AppendLine(hasBackward ? "ИТОГИ (4/4)" : "ИТОГИ (3/3)");
        pageFinal.AppendLine("=============");
        pageFinal.AppendLine($"Погрешн: {maxGamma:F2}%");
        pageFinal.AppendLine($"Допуск:  {tolerance:F2}%");
        pageFinal.AppendLine("");
        
        if (isPassed)
            pageFinal.AppendLine("РЕЗУЛЬТАТ: ГОДЕН");
        else
            pageFinal.AppendLine("РЕЗУЛЬТАТ: БРАК");
        
        pageFinal.AppendLine("\nEsc - выход");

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
    private void StartCalibrationProcess()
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
}