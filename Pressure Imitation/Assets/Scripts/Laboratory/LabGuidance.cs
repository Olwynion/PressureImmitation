namespace Laboratory
{
    public enum LabMode { Learning, Assessment }

    public static class LabGuidance
    {
        public static string ModeTitle(LabMode mode) => mode == LabMode.Learning ? "Обучение" : "Проверка";

        public static string Configuration(LabDefinition d)
        {
            return "ИКСУ → Поверка ПД: " + (d.Mechanical ? "Механический ПД" : "Электронный ПД") +
                "; эталон — " + d.ReferenceUnit + "; поверяемый — " + d.Unit +
                "; пределы " + d.Lower + "…" + d.Upper + " " + d.Unit +
                (d.Mechanical ? "." : "; выход 4–20 мА.") + " Пределы вводятся кнопками ИКСУ в пункте «Пределы диапазона».";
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
                case LabPhase.TrialZero: return "Сбросьте давление до нуля вентилем помпы.";
                case LabPhase.Ready:
                    if (!powered) return "Возьмите ИКСУ и включите его кнопкой ON/OFF. " + Configuration(s.Definition);
                    return configured ? "Настройки проверены. В меню ИКСУ выберите «Начать поверку»." : Configuration(s.Definition);
                case LabPhase.Hold: return "Выдерживайте " + s.Definition.HoldPressure + " " + s.Definition.Unit + " непрерывно 300 с. Осталось " + UnityEngine.Mathf.CeilToInt(s.Definition.HoldSeconds - s.HoldElapsed) + " с учебного времени.";
                default: return (s.IsBackward ? "Подойдите к точке со стороны большего давления: " : "Подойдите к точке со стороны меньшего давления: ") +
                    s.Target + " " + s.Definition.Unit + ". " + (s.Definition.Mechanical ? "Считайте стрелку, внесите показание в журнал." : "Считайте показания ИКСУ.") + " Запишите точку кнопкой FIXED STEPS/ENTER.";
            }
        }
    }
}
