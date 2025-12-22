using System;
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
        [Header("Ссылки")]
        [SerializeField] private DisplayManager displayManager;
        [SerializeField] private MenuSystem menuSystem;
        [SerializeField] private InputHandler inputHandler;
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
    
        // В начале класса MainController
        private string tempInputString = ""; // Буфер для ввода чисел/времени
        private float messageTimer = 0f;     // Таймер для временных сообщений


        public enum AppState
        {
            Off, MainMenu, Measurement, Calibration, Editing, RangeSetup, CalibrationProcess, ArchiveRecordView,
            SetupAverage, SetupPrecision, SetupTime, SetupDate, SetupContrast, InfoView, TemporaryMessage, ArchiveList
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

            if (pressureMeasurement.IsActive())
            {
                pressureMeasurement.UpdateMeasurement(Time.deltaTime);
            }
        
            if (currentState == AppState.TemporaryMessage)
            {
                messageTimer -= Time.deltaTime;
                if (messageTimer <= 0)
                {
                    // Возвращаемся в меню или куда надо
                    currentState = AppState.MainMenu; 
                    // А лучше запоминать prevState, но для простоты MainMenu
                    RenderMenu();
                }
                return; // Не рисуем ничего другого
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
            inputHandler.OnArchiveButton += HandleRecButton;
        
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
            // Защита от рекурсивного вызова
            if (_isRenderingMenu) return;
            _isRenderingMenu = true;

            try
            {
                if (currentState == AppState.ArchiveList)
                {
                    var records = menuSystem.GetArchiveRecords();
                    if (records.Count == 0)
                    {
                        displayManager.DisplayText("АРХИВ ПУСТ", false, false);
                        return;
                    }

                    // Рисуем список (упрощенно: 3-4 записи на экран)
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("АРХИВ ЗАПИСЕЙ");
        
                    int start = archiveScrollIndex;
                    int end = Mathf.Min(start + 4, records.Count); // 4 строки макс

                    for (int i = start; i < end; i++)
                    {
                        string prefix = (i == selectedArchiveIndex) ? ">" : " ";
                        var r = records[i];
                        // Формат: > 01.01 12:00 Поверка
                        sb.AppendLine($"{prefix} {r.timestamp:dd.MM HH:mm} {r.title}");
                    }
        
                    // Индикаторы прокрутки
                    string arrows = "";
                    if (archiveScrollIndex > 0) arrows += "▲";
                    if (end < records.Count) arrows += "▼";
        
                    displayManager.DisplayText(sb.ToString(), false, true); // true = режим меню (моноширинный)
                    displayManager.SetIndicatorText(arrows);
                    return;
                }

                if (currentState == AppState.ArchiveRecordView)
                {
                    if (currentRecord != null)
                    {
                        string view = $"ЗАПИСЬ #{currentRecord.id}\n" +
                                      $"{currentRecord.timestamp:dd.MM.yyyy HH:mm}\n" +
                                      "----------------\n" +
                                      currentRecord.fullData;
                        displayManager.DisplayText(view, false, false);
                    }
                    return;
                }
            
                // Если прибор выключен — ничего не рисуем
                if (currentState == AppState.Off) return;

                // Если это временное сообщение (например, "Сохранено"), не перерисовываем
                if (currentState == AppState.TemporaryMessage) return;

                // --- 1. ОБРАБОТКА СПЕЦИАЛЬНЫХ ЭКРАНОВ НАСТРОЙКИ ---
            
                // Настройка усреднения
                if (currentState == AppState.SetupAverage)
                {
                    string avgTxt = $"Усреднение\nВведите [1..100]:\n> {tempInputString}";
                    displayManager.DisplayText(avgTxt, false, false);
                    return;
                }

                // Настройка точности
                if (currentState == AppState.SetupPrecision)
                {
                    string precTxt = $"Точность\nВведите [0..4]:\n> {tempInputString}";
                    displayManager.DisplayText(precTxt, false, false);
                    return;
                }

                // Настройка времени (формат ввода HHmmss)
                if (currentState == AppState.SetupTime)
                {
                    string t = tempInputString.PadRight(6, '_');
                    string tFmt = $"{t[0]}{t[1]}:{t[2]}{t[3]}:{t[4]}{t[5]}";
                    displayManager.DisplayText($"Время\n{tFmt}", false, false);
                    return;
                }

                // Настройка даты (формат ввода ddMMyyyy)
                if (currentState == AppState.SetupDate)
                {
                    string d = tempInputString.PadRight(8, '_');
                    // Проверка длины, чтобы не вылететь за границы массива
                    if (d.Length < 8) d = new string('_', 8);
                
                    string dFmt = $"{d[0]}{d[1]}.{d[2]}{d[3]}.{d[4]}{d[5]}{d[6]}{d[7]}";
                    displayManager.DisplayText($"Дата\n{dFmt}", false, false);
                    return;
                }

                // Настройка контраста
                if (currentState == AppState.SetupContrast)
                {
                    int contrast = menuSystem.GetSettings().contrast;
                    displayManager.DisplayText($"Контраст: {contrast}%\nНажмите Вверх/Вниз\nдля изменения", false, false);
                    return;
                }

                // Информационный экран
                if (currentState == AppState.InfoView)
                {
                    displayManager.DisplayText("О приборе\nИКСУ-260Ex\nSW 1.2 PCB 1.3\nwww.elemer.ru", false, false);
                    return;
                }

                // Редактирование диапазона (Range Setup)
                if (currentState == AppState.RangeSetup)
                {
                    // Здесь логика отрисовки уже есть внутри UpdateRangeSetupDisplay, 
                    // но если RenderMenu вызывается принудительно, можно вызвать его снова.
                    // UpdateRangeSetupDisplay(); // Обычно вызывается при вводе цифр
                    return; 
                }

                // --- 2. СТАНДАРТНОЕ МЕНЮ И РЕЗУЛЬТАТЫ ---

                bool isResults = menuSystem.IsInResultsMode;
                bool isMenu = !isResults; // Если мы в результатах, то это не обычное меню

                // Если мы в режиме результатов (просмотр таблицы)
                if (isResults)
                {
                    // Отображаем текущую страницу результатов
                    string resultText = menuSystem.GetCurrentDisplayText();
                    string indicator = menuSystem.GetIndicatorText(); // "1/4" и т.д.
                
                    displayManager.DisplayText(resultText, false, false);
                    displayManager.SetIndicatorText(indicator);
                }
                else
                {
                    // Обычное навигационное меню
                    // 3 строки пунктов + заголовок
                    string menuText = menuSystem.GetCurrentDisplayText();
                    string indicators = menuSystem.GetIndicatorText(); // Стрелочки прокрутки
                
                    // Третий аргумент true говорит DisplayManager'у, что это именно Меню (для форматирования)
                    displayManager.DisplayText(menuText, false, true);
                    displayManager.SetIndicatorText(indicators);
                }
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
                displayManager.SetDisplayContrast(menuSystem.GetSettings().contrast);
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

        private void HandleRecButton()
        {
            // Работает только в режиме Измерения
            if (currentState == AppState.Measurement)
            {
                // 1. Получаем текущие данные (сглаженные)
                float pressure = pressureMeasurement.CurrentPressure;
                string unit = pressureMeasurement.GetCurrentUnit();
        
                // Получаем ток (если нужно)
                float current = pressureMeasurement.CurrentCurrent; 
        
                // Получаем настройки точности для форматирования
                int prec = menuSystem.GetSettings().precision;
                string pStr = pressure.ToString("F" + prec);
                string iStr = current.ToString("F2");

                // 2. Формируем данные для архива
                // Заголовок в списке
                string title = "Измерение"; 
        
                // Краткое описание в списке
                string desc = $"{pStr} {unit}"; 
        
                // Полный текст при просмотре записи
                StringBuilder fullData = new StringBuilder();
                fullData.AppendLine($"Дата: {menuSystem.GetDeviceTime():dd.MM.yyyy HH:mm:ss}");
                fullData.AppendLine($"Режим: Давление");
                fullData.AppendLine($"Значение: {pStr} {unit}");
                // Можно добавить ток, если он актуален
                // fullData.AppendLine($"Ток: {iStr} мА");

                // 3. Сохраняем в память
                menuSystem.AddToArchive(title, desc, fullData.ToString());

                // 4. Визуальное подтверждение (мигание экрана)
                // Вместо вывода текста "Сохранено"
                displayManager.FlashDisplay(0.15f);
            }
        }

        private void HandleUpButton()
        {
            if (currentState == AppState.ArchiveList)
            {
                if (selectedArchiveIndex > 0)
                {
                    selectedArchiveIndex--;
                    // Скроллинг
                    if (selectedArchiveIndex < archiveScrollIndex)
                        archiveScrollIndex = selectedArchiveIndex;
                    RenderMenu();
                }
                return;
            }
        
            if (currentState == AppState.ArchiveRecordView)
            {
                var records = menuSystem.GetArchiveRecords();
                if (records.Count == 0) return;

                int currentIndex = records.IndexOf(currentRecord);
        
                // Циклический переход
                if (currentIndex > 0)
                {
                    currentIndex--; // Обычный переход назад
                }
                else
                {
                    currentIndex = records.Count - 1; // Переход в конец (loop)
                }

                // Применяем
                selectedArchiveIndex = currentIndex; // Синхронизация списка
                EnterArchiveRecordView(records[currentIndex]);
                return;
            }
        
            if (currentState == AppState.SetupContrast)
            {
                var s = menuSystem.GetSettings();
                if (s.contrast < 100)
                {
                    s.contrast += 5;
            
                    // ВЫЗОВ ОБНОВЛЕНИЯ ДИСПЛЕЯ
                    displayManager.SetDisplayContrast(s.contrast);
            
                    RenderMenu();
                }
                return;
            }
        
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
            if (currentState == AppState.ArchiveList)
            {
                var list = menuSystem.GetArchiveRecords();
                if (selectedArchiveIndex < list.Count - 1)
                {
                    selectedArchiveIndex++;
                    // Скроллинг (4 элемента на экран)
                    if (selectedArchiveIndex >= archiveScrollIndex + 4)
                        archiveScrollIndex = selectedArchiveIndex - 3;
                    RenderMenu();
                }
                return;
            }
        
            if (currentState == AppState.ArchiveRecordView)
            {
                var records = menuSystem.GetArchiveRecords();
                if (records.Count == 0) return;

                int currentIndex = records.IndexOf(currentRecord);
        
                // Циклический переход
                if (currentIndex < records.Count - 1)
                {
                    currentIndex++; // Обычный переход вперед
                }
                else
                {
                    currentIndex = 0; // Переход в начало (loop)
                }

                // Применяем
                selectedArchiveIndex = currentIndex;
                EnterArchiveRecordView(records[currentIndex]);
                return;
            }
        
            if (currentState == AppState.SetupContrast)
            {
                var s = menuSystem.GetSettings();
                if (s.contrast > 0)
                {
                    s.contrast -= 5;
            
                    // ВЫЗОВ ОБНОВЛЕНИЯ ДИСПЛЕЯ
                    displayManager.SetDisplayContrast(s.contrast);

                    RenderMenu();
                }
                return;
            }
        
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
            if (currentState == AppState.ArchiveList)
            {
                var list = menuSystem.GetArchiveRecords();
                if (list.Count > 0 && selectedArchiveIndex < list.Count)
                {
                    EnterArchiveRecordView(list[selectedArchiveIndex]);
                }
                return;
            }

            switch (currentState)
            {
                case AppState.SetupAverage:
                    if (int.TryParse(tempInputString, out int avg))
                    {
                        avg = Mathf.Clamp(avg, 1, 100);
                        menuSystem.GetSettings().averaging = avg;
                        GoBackToMenu();
                    }
                    break;
                case AppState.SetupPrecision:
                    if (int.TryParse(tempInputString, out int prec))
                    {
                        prec = Mathf.Clamp(prec, 0, 4);
                        menuSystem.GetSettings().precision = prec;
                        GoBackToMenu();
                    }
                    break;
                case AppState.SetupTime: // Ввод времени HHmmss
                    if (tempInputString.Length == 6)
                    {
                        // Парсим часы, минуты, секунды
                        if (int.TryParse(tempInputString.Substring(0, 2), out int hh) &&
                            int.TryParse(tempInputString.Substring(2, 2), out int mm) &&
                            int.TryParse(tempInputString.Substring(4, 2), out int ss))
                        {
                            // Валидация
                            if (hh >= 0 && hh < 24 && mm >= 0 && mm < 60 && ss >= 0 && ss < 60)
                            {
                                // Создаем новую дату на основе текущей даты + новое время
                                DateTime current = menuSystem.GetDeviceTime();
                                DateTime newTime = new DateTime(current.Year, current.Month, current.Day, hh, mm, ss);
                        
                                // Вычисляем смещение относительно реального времени
                                menuSystem.GetSettings().timeOffset = newTime - DateTime.Now;
                        
                                GoBackToMenu();
                            }
                        }
                    }
                    break;

                case AppState.SetupDate: // Ввод даты ddMMyyyy
                    if (tempInputString.Length == 8)
                    {
                        if (int.TryParse(tempInputString.Substring(0, 2), out int dd) &&
                            int.TryParse(tempInputString.Substring(2, 2), out int MM) &&
                            int.TryParse(tempInputString.Substring(4, 4), out int yyyy))
                        {
                            try
                            {
                                DateTime current = menuSystem.GetDeviceTime();
                                DateTime newDate = new DateTime(yyyy, MM, dd, current.Hour, current.Minute, current.Second);
                            
                                // Вычисляем смещение
                                menuSystem.GetSettings().timeOffset = newDate - DateTime.Now;
                            
                                GoBackToMenu();
                            }
                            catch { /* Неверная дата (например, 32 число) */ }
                        }
                    }
                    break;

                case AppState.SetupContrast:
                    // Просто выходим, значение меняется сразу кнопками
                    GoBackToMenu();
                    break;
            
                case AppState.InfoView:
                    GoBackToMenu();
                    break;
                // ... Time/Date требуют парсинга, логика аналогична ...
            }
        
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
    
        private void GoBackToMenu()
        {
            // Возвращаем контроллер в состояние главного меню (навигации)
            // В зависимости от того, откуда пришли, это может быть MainMenu или Calibration.
            // Но так как "Настройка" (Setup) доступна из главного меню, ставим MainMenu.
            currentState = AppState.MainMenu; 
    
            // В MenuSystem мы находимся "внутри" пункта (например, на экране ввода "Усреднение").
            // Нам нужно вернуться в список пунктов меню "Настройка".
            menuSystem.GoBack(); 
    
            // Перерисовываем меню
            RenderMenu();
            displayManager.UpdateStatus("");
        }
    
        private void HandleEscapeButton()
        {
            if (currentState == AppState.ArchiveRecordView)
            {
                EnterArchiveList(); // Назад к списку
                return;
            }
            if (currentState == AppState.ArchiveList)
            {
                GoBackToMenu(); // Назад в меню "Архив"
                return;
            }

            // 1. Выход из режимов настройки (новые состояния)
            if (currentState == AppState.SetupAverage ||
                currentState == AppState.SetupPrecision ||
                currentState == AppState.SetupTime ||
                currentState == AppState.SetupDate ||
                currentState == AppState.SetupContrast ||
                currentState == AppState.InfoView)
            {
                tempInputString = ""; // Очистка буфера
                GoBackToMenu();       // Возврат в меню
                return;
            }

            // 2. Стандартная обработка остальных режимов
            switch (currentState)
            {
                case AppState.Measurement:
                    ExitMeasurementMode();
                    break;

                case AppState.MainMenu:
                case AppState.Calibration: // Меню "Поверка"
                    // Пытаемся подняться по меню вверх
                    if (menuSystem.GoBack())
                    {
                        RenderMenu();
                        displayManager.UpdateStatus("");
                    }
                    break;

                case AppState.Editing:
                    isEditingNumber = false;
                    currentState = AppState.MainMenu;
                    RenderMenu();
                    break;

                case AppState.RangeSetup:
                    // Возврат из настройки диапазона в меню Поверки
                    currentState = AppState.Calibration;
                    isEditingRange = false;
                    RenderMenu();
                    displayManager.UpdateStatus("");
                    break;

                case AppState.CalibrationProcess:
                    // Прерывание поверки
                    currentState = AppState.Calibration;
                    menuSystem.GetCalibrationData().isCalibrationActive = false;
                    RenderMenu();
                    displayManager.UpdateStatus("");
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
        
            displayManager.DisplayText("", isMeasurement: true, isMenu: false);
    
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
                calData.calibrationPoints.Add(new MenuSystem.CalibrationPoint { targetPressure = p });
            }
        }

        private void StartCalibrationProcess()
        {
            currentState = AppState.CalibrationProcess;
            var calData = menuSystem.GetCalibrationData();

            // ВСЕГДА пересоздаем точки перед новой поверкой, чтобы гарантировать их наличие
            // (даже если они были, лучше начать с чистых, чтобы индекс 0 был валиден)
            if (calData.calibrationPoints == null) 
                calData.calibrationPoints = new System.Collections.Generic.List<MenuSystem.CalibrationPoint>();
        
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

            // --- Логика стабилизации и эмуляции (ВАШ СТАРЫЙ КОД) ---
        
            // Получаем чистое физическое давление (оно нужно всегда для расчетов)
            float rawPressure = pressureMeasurement.CurrentPressure; // МПа
            float cleanPressureInTestUnits = pressureMeasurement.ConvertPressure(
                rawPressure,
                pressureMeasurement.BaseUnit,
                calData.testSensorUnit
            );

            // Таймер обновления "грязных" данных
            _displayUpdateTimer += Time.deltaTime;

            if (_displayUpdateTimer >= UPDATE_INTERVAL)
            {
                _displayUpdateTimer = 0f;

                // 1. Спрашиваем эмулятор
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
                _cachedSimulatedCurrent = 4f + (16f * k_emu);
                pressureMeasurement.CurrentCurrent = _cachedSimulatedCurrent;
            }
            else
            {
                pressureMeasurement.CurrentCurrent = _cachedSimulatedCurrent;
            }

            // --- Отрисовка интерфейса (С ДИНАМИЧЕСКОЙ ТОЧНОСТЬЮ) ---

            // 1. Получаем точность из настроек
            int precision = menuSystem.GetSettings().precision;
            string fmt = "F" + precision; // Например, "F1", "F2", "F3"

            var pt = calData.calibrationPoints[calData.currentCalibrationStep];
            string direction = pt.forwardCompleted ? "ОБРАТНЫЙ ХОД" : "ПРЯМОЙ ХОД";
            int step  = calData.currentCalibrationStep + 1;
            int total = calData.calibrationPoints.Count;

            // 1) Эталонное фактическое давление (Ref Fact)
            float refPressureDisplay = pressureMeasurement.ConvertPressure(
                rawPressure,
                pressureMeasurement.BaseUnit,
                calData.refSensorUnit
            );
            string refStr = refPressureDisplay.ToString(fmt); // Было F4

            // 2) Целевая точка (Ref Zad)
            float targetRef = pressureMeasurement.ConvertPressure(
                pt.targetPressure,
                calData.testSensorUnit,
                calData.refSensorUnit
            );
            string targetRefStr = targetRef.ToString(fmt); // Было F3

            // 3) Измеренный ток (обычно оставляют 2-3 знака, не зависящие от давления)
            float measuredCurrent = pressureMeasurement.CurrentCurrent; 
            string curStr = measuredCurrent.ToString("F2"); 

            // 4) Давление поверяемого датчика Pизм
            float pLower = calData.lowerLimit;
            float pUpper = calData.upperLimit;
            float pSpan  = pUpper - pLower;

            float pMeas = pLower;
            if (calData.outputSignal == "4-20 мА" || calData.outputSignal == "4-20" || true) 
            {
                float k = Mathf.Clamp01((measuredCurrent - 4f) / 16f);
                pMeas = pLower + pSpan * k;
            }
            string pMeasStr = pMeas.ToString(fmt); // Было F4

            // 5) Погрешность
            float absErr = Mathf.Abs(pMeas - cleanPressureInTestUnits);
            float errPercent = (pSpan > 0.0001f) ? (absErr / pSpan * 100f) : 0f;
            string errStr = errPercent.ToString("F2"); // Погрешность в % лучше оставить фиксированной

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
            if (currentState == AppState.SetupAverage || 
                currentState == AppState.SetupPrecision ||
                currentState == AppState.SetupTime ||
                currentState == AppState.SetupDate)
            {
                // Лимиты длины
                int maxLen = 10;
                if (currentState == AppState.SetupAverage) maxLen = 3;
                if (currentState == AppState.SetupPrecision) maxLen = 1;
                if (currentState == AppState.SetupTime) maxLen = 6;
                if (currentState == AppState.SetupDate) maxLen = 8;

                if (tempInputString.Length < maxLen)
                {
                    tempInputString += digit.ToString();
                    RenderMenu();
                }
                return;
            }
        
            if (currentState == AppState.RangeSetup || currentState == AppState.Editing)
            {
                currentInput += digit.ToString();
                if (currentState == AppState.RangeSetup) UpdateRangeSetupDisplay();
            }
        }

        private void HandleMinusButton() { /* ... */ }

        private void HandleShiftButton()
        {
            // 1. Обработка удаления символа в новых режимах настройки
            if (currentState == AppState.SetupAverage ||
                currentState == AppState.SetupPrecision ||
                currentState == AppState.SetupTime ||
                currentState == AppState.SetupDate)
            {
                if (!string.IsNullOrEmpty(tempInputString))
                {
                    // Удаляем последний символ
                    tempInputString = tempInputString.Substring(0, tempInputString.Length - 1);
                    RenderMenu();
                }
                return;
            }

            // 2. Стандартная обработка (редактирование диапазона или числа)
            if (!isEditingRange && !isEditingNumber) return;

            if (!string.IsNullOrEmpty(currentInput))
            {
                currentInput = currentInput.Substring(0, currentInput.Length - 1);
        
                // Обновление экрана
                string displayValue = string.IsNullOrEmpty(currentInput) ? "0" : currentInput;
        
                if (isEditingRange)
                {
                    UpdateRangeSetupDisplay(); // Специальный метод для диапазона
                }
                else if (isEditingNumber)
                {
                    displayManager.DisplayText(displayValue, false, false);
                }
            }
        }

        private void CompleteNumberEditing() { /* ... */ }

        private void UpdateTime()
        {
            // Используем время из menuSystem (с учетом смещения), а не DateTime.Now
            DateTime devTime = menuSystem.GetDeviceTime(); 
            displayManager.UpdateTime(devTime.ToString("HH:mm"));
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
    
        public void EnterSetupAverage()
        {
            currentState = AppState.SetupAverage;
            tempInputString = menuSystem.GetSettings().averaging.ToString();
            RenderMenu(); // Перерисует экран под новый режим
        }

        public void EnterSetupPrecision()
        {
            currentState = AppState.SetupPrecision;
            tempInputString = menuSystem.GetSettings().precision.ToString();
            RenderMenu();
        }

        public void EnterSetupTime()
        {
            currentState = AppState.SetupTime;
            // Формат ЧЧММСС для простоты ввода цифрами
            tempInputString = menuSystem.GetDeviceTime().ToString("HHmmss"); 
            RenderMenu();
        }

        public void EnterSetupDate()
        {
            currentState = AppState.SetupDate;
            tempInputString = menuSystem.GetDeviceTime().ToString("ddMMyyyy");
            RenderMenu();
        }

        public void EnterSetupContrast()
        {
            currentState = AppState.SetupContrast;
            RenderMenu();
        }

        public void EnterInfoView()
        {
            currentState = AppState.InfoView;
            RenderMenu();
        }

        public void ShowMessage(string msg, float duration)
        {
            currentState = AppState.TemporaryMessage;
            messageTimer = duration;
            displayManager.DisplayText(msg, false, false);
        }
    
        // Поля для навигации по архиву
        private int archiveScrollIndex = 0;
        private int selectedArchiveIndex = 0;
        private MenuSystem.ArchiveRecord currentRecord = null;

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

    }
}
