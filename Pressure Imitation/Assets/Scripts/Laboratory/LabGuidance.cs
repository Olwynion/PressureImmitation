namespace Laboratory
{
    public enum LabMode { Learning, Assessment }

    public static class LabGuidance
    {
        public static string Live(LabSession s, IKCSU260.Menu.MenuSystem.CalibrationData data, bool powered,
            float manifoldMpa, float sensorMpa, bool manualReading)
        {
            if (s.Mode == LabMode.Assessment) return Next(s, false, powered);
            var d = s.Definition;
            if (s.ShutdownCompleted) return "Работа завершена. Откройте «Завершение и протокол» [J], чтобы распечатать результаты.";
            if (s.CanFinish)
            {
                if (!s.ValveOpen && UnityEngine.Mathf.Abs(sensorMpa) > LabSession.DepressurizedToleranceMpa)
                    return "В датчике заперто давление. Откройте его вентиль, затем плавно сбросьте давление к нулю.";
                if (UnityEngine.Mathf.Abs(manifoldMpa) > LabSession.DepressurizedToleranceMpa || UnityEngine.Mathf.Abs(sensorMpa) > LabSession.DepressurizedToleranceMpa)
                    return "Возьмите помпу и удерживайте [" + SettingsManager.valveRotateLeft + "] для сброса к нулю, затем [" + SettingsManager.valveRotateRight + "] для закрытия сброса. Вентиль датчика оставьте открытым. Не снимайте шланг под давлением.";
                if (!s.ZeroChecked)
                {
                    if (!s.PneumaticConnected) return "Для проверки нуля восстановите шланг между помпой и коллектором.";
                    if (!s.ReferenceConnected) return "Для проверки нуля восстановите соединение ПДЭ с интерфейсом «Инт» ИКСУ.";
                    if (!d.Mechanical && !s.SignalConnected) return "Для проверки нуля восстановите токовую цепь датчика и ИКСУ.";
                    if (!d.Mechanical && !s.CorrectPolarity) return "Исправьте полярность токовой цепи перед проверкой нуля: минус слева, плюс справа.";
                    if (!s.ValveOpen) return "Откройте вентиль выбранного датчика для проверки нуля.";
                    if (!powered) return "Включите ИКСУ кнопкой ON/OFF для проверки нуля.";
                    return d.Mechanical ? "Считайте показание стрелки при нуле. В разделе «Завершение и протокол» [J] внесите его и нажмите «Проверить ноль»." :
                        "Давление сброшено. В разделе «Завершение и протокол» [J] нажмите «Проверить ноль».";
                }
                if (s.ValveOpen) return "Ноль сохранён. Полностью закройте вентиль выбранного датчика.";
                if (s.SignalConnected) return "Отсоедините токовый кабель датчика от ИКСУ.";
                if (s.ReferenceConnected) return "Отсоедините кабель эталонного ПДЭ от ИКСУ.";
                if (s.PneumaticConnected) return "Отсоедините шланг помпы от коллектора.";
                if (powered) return "Выключите ИКСУ кнопкой ON/OFF.";
                if (string.IsNullOrWhiteSpace(s.StudentName) || string.IsNullOrWhiteSpace(s.StudentGroup))
                    return "Откройте «Завершение и протокол» [J], укажите ФИО и группу.";
                return "Нажмите «Завершить работу» в разделе «Завершение и протокол» [J].";
            }
            if (!s.ConnectionsReady || s.Phase == LabPhase.Preparation || s.Phase == LabPhase.TrialPressure || s.Phase == LabPhase.TrialZero)
                return Next(s, false, powered);
            if (s.DirectionViolated) return "Нарушено направление хода. В журнале [J] нажмите «Новый цикл», безопасно отключите оборудование и повторите поверку.";
            if (s.Phase == LabPhase.Ready)
            {
                if (!powered) return "Возьмите ИКСУ в левую руку и включите кнопкой ON/OFF. Откройте «Поверка ПД».";
                if (data.testSensorType != (d.Mechanical ? "Механический ПД" : "Электронный ПД"))
                    return "ИКСУ → Поверка ПД → «" + (d.Mechanical ? "Механический ПД" : "Электронный ПД") + "» → ENTER.";
                if (data.refSensorUnit != d.ReferenceUnit) return "На ИКСУ выберите единицы эталонного датчика «" + d.ReferenceUnit + "» → ENTER.";
                if (!d.Mechanical && data.testSensorUnit != d.Unit) return "Выберите единицы поверяемого датчика «" + d.Unit + "» → ENTER.";
                if (!d.Mechanical && data.outputSignal != "4-20 мА") return "Выберите выход поверяемого датчика «4-20 мА» → ENTER.";
                if (!d.Mechanical && (!UnityEngine.Mathf.Approximately(data.lowerLimit, d.Lower) || !UnityEngine.Mathf.Approximately(data.upperLimit, d.Upper)))
                    return "Введите верхний предел " + d.Upper + ", нижний " + d.Lower + " " + d.Unit + ". Переключайте поле стрелками, подтвердите ENTER.";
                return "Настройка завершена. Перейдите к поверке и записи первой точки на ИКСУ.";
            }
            if (s.Phase == LabPhase.Hold)
                return Next(s, true, powered) + " Оставьте вентиль датчика открытым. Поддерживайте заданное давление. Выход за допуск начинает выдержку заново.";
            float pressure = LabDefinition.Convert(manifoldMpa, "МПа", d.Unit);
            if (!s.TargetReached && UnityEngine.Mathf.Abs(pressure - s.Target) > d.TargetTolerance)
                return (s.IsBackward ? "Обратный" : "Прямой") + " ход: установите по эталону " + s.Target + " " + d.Unit +
                    (s.Target < 0 ? ". Помпа — вакуум." : ". Помпа — давление.") + " Точная регулировка — в журнале [J], сброс — клапаном помпы.";
            if (d.Mechanical && !manualReading) return "Точка " + s.Target + " " + d.Unit + " установлена. Считайте стрелку манометра и внесите показание в журнал [J].";
            return "Точка " + s.Target + " " + d.Unit + " достигнута. Нажмите REC на ИКСУ для записи и перехода дальше. Будут записаны фактические показания приборов.";
        }

        public static string ModeTitle(LabMode mode) => mode == LabMode.Learning ? "Обучение" : "Проверка";

        public static string Configuration(LabDefinition d)
        {
            return "ИКСУ → Поверка ПД: " + (d.Mechanical ? "Механический ПД" : "Электронный ПД") +
                "; эталон — " + d.ReferenceUnit + "; поверяемый — " + d.Unit +
                "; пределы " + d.Lower + "…" + d.Upper + " " + d.Unit +
                (d.Mechanical ? ". После единиц эталона открывается рабочий экран." : "; выход 4–20 мА. Затем введите верхний и нижний пределы, подтвердите ENTER.");
        }

        public static string Next(LabSession s, bool configured, bool powered)
        {
            if (s.Mode == LabMode.Assessment)
                return s.WorkCompleted ? "Проверка завершена. Результаты действий и измерений сохранены в протоколе." : s.CanFinish ? "Выполните завершение работы и оформите протокол." :
                    "Самостоятельно соберите схему на стенде, настройте ИКСУ и выполните методику. Используйте паспорт прибора и пособие. Запуск и запись — кнопками ИКСУ.";
            if (s.ShutdownCompleted) return "Оборудование отключено. Протокол доступен в разделе «Завершение и протокол».";
            if (s.CanFinish) return "Откройте «Завершение и протокол»: сбросьте давление, проверьте ноль, закройте вентиль, снимите соединения и выключите ИКСУ. Укажите ФИО и группу.";
            if (!s.PneumaticConnected) return "Соедините пневматический выход помпы со входом коллектора: выберите два разъёма на стенде.";
            if (!s.ReferenceConnected) return "Соедините цифровой выход ПДЭ с интерфейсом «Инт» ИКСУ.";
            if (!s.Definition.Mechanical && !s.SignalConnected) return "Соедините токовый выход выбранного датчика с измерительным входом ИКСУ.";
            if (!s.Definition.Mechanical && !s.CorrectPolarity) return "Проверьте полярность токовой цепи: минус слева, плюс справа.";
            if (!s.ValveOpen) return "Откройте вентиль №" + (LabValveBank.BranchFor(s.Definition.Kind) + 1) + " выбранного прибора.";
            switch (s.Phase)
            {
                case LabPhase.Preparation: return "Схема собрана. Нажмите «Опробование» в журнале.";
                case LabPhase.TrialPressure: return "Поднимите давление до " + s.Definition.TrialPressure + " " + s.Definition.Unit + ". Затем сбросьте его до нуля.";
                case LabPhase.TrialZero: return "Сбросьте давление до нуля: возьмите помпу и удерживайте [" + SettingsManager.valveRotateLeft + "]. Затем закройте сброс клавишей [" + SettingsManager.valveRotateRight + "].";
                case LabPhase.Ready:
                    if (!powered) return "Возьмите ИКСУ и включите его кнопкой ON/OFF. " + Configuration(s.Definition);
                    return configured ? "Настройки проверены. Откройте рабочий экран поверки ИКСУ. Запись — кнопкой REC." : Configuration(s.Definition);
                case LabPhase.Hold: return "Выдерживайте " + s.Definition.HoldPressure + " " + s.Definition.Unit + " непрерывно 300 с. Осталось " + UnityEngine.Mathf.CeilToInt(s.Definition.HoldSeconds - s.HoldElapsed) + " с учебного времени.";
                default: return (s.IsBackward ? "Подойдите к точке со стороны большего давления: " : "Подойдите к точке со стороны меньшего давления: ") +
                    s.Target + " " + s.Definition.Unit + ". " + (s.Definition.Mechanical ? "Считайте стрелку, внесите показание в журнал." : "Считайте показания ИКСУ.") + " Запишите точку кнопкой REC.";
            }
        }
    }
}
