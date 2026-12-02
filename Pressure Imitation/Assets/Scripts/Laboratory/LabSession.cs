namespace Laboratory
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using UnityEngine;

    [Serializable]
    public sealed class LabObservation
    {
        public float Target, ReferenceForward, ReadingForward, ReferenceBackward, ReadingBackward;
        public bool ForwardDone, BackwardDone;
        public double ForwardSeconds, BackwardSeconds;
        public float ErrorForward => ReferenceForward - ReadingForward;
        public float ErrorBackward => ReferenceBackward - ReadingBackward;
        public float Gamma(float span) => Mathf.Max(ForwardDone ? Mathf.Abs(ErrorForward) : 0,
            BackwardDone ? Mathf.Abs(ErrorBackward) : 0) / span * 100f;
        public float RawVariation(float span) => ForwardDone && BackwardDone ? Mathf.Abs(ReadingForward - ReadingBackward) / span * 100f : 0;
        // Сравнение отклонений от эталона исключает разницу фактических нагрузок двух ходов.
        public float Variation(float span) => ForwardDone && BackwardDone ? Mathf.Abs(ErrorForward - ErrorBackward) / span * 100f : 0;
        public bool MatchingReferences(float span) => ForwardDone && BackwardDone && Mathf.Abs(ReferenceForward - ReferenceBackward) <= span * 0.000001f;
    }

    public sealed class LabSession
    {
        public LabDefinition Definition { get; }
        public LabPhase Phase { get; private set; } = LabPhase.Preparation;
        public IReadOnlyList<LabObservation> Rows => _rows;
        private readonly List<LabObservation> _rows = new List<LabObservation>();
        public int Index { get; private set; }
        public float HoldElapsed { get; private set; }
        public float TimeScale { get; private set; } = 1f;
        public double Elapsed { get; private set; }
        public DateTime StartedUtc { get; private set; } = DateTime.UtcNow;
        public bool PneumaticConnected { get; private set; }
        public bool ReferenceConnected { get; private set; }
        public bool SignalConnected { get; private set; }
        public bool CorrectPolarity { get; private set; } = true;
        public bool ValveOpen { get; private set; }
        public string Message { get; private set; } = "Подготовьте подключение и откройте нужную линию";
        private float _lastPressure, _directionExtreme;
        private bool _hasPressure, _wrongDirection;
        public bool DirectionViolated => _wrongDirection;
        public bool TargetReached { get; private set; }
        private float _pointPrevious;
        private bool _hasPointPrevious;
        public bool Complete => Phase == LabPhase.Complete;
        public bool IsBackward => Phase == LabPhase.Backward;
        public LabFault Fault { get; private set; }
        public LabMode Mode { get; private set; }
        public int RejectedActions { get; private set; }
        public string IksuConfiguration { get; private set; } = "Не подтверждена";
        public string StudentName { get; private set; } = "";
        public string StudentGroup { get; private set; } = "";
        public string Instructor { get; private set; } = "";
        public string StudentConclusion { get; private set; } = "";
        public string CancellationReason { get; private set; } = "";
        public bool AssemblyVerified { get; private set; }
        public bool ConfigurationVerified { get; private set; }
        public readonly List<string> ActionLog = new List<string>();
        public void SetStudentConclusion(string conclusion)
        {
            if (!ShutdownCompleted && (conclusion == "ГОДЕН" || conclusion == "НЕ ГОДЕН")) StudentConclusion = conclusion;
        }
        public bool ZeroChecked { get; private set; }
        public float ZeroReferenceMpa { get; private set; }
        public float ZeroReading { get; private set; }
        public bool ZeroWithinTolerance => ZeroChecked && Mathf.Abs(ZeroReading) <= Definition.Span * Definition.Accuracy / 100f;
        public DateTime? ZeroCheckedUtc { get; private set; }
        public DateTime? FinishedUtc { get; private set; }
        public bool ShutdownCompleted { get; private set; }
        public bool WorkCompleted => Complete && ShutdownCompleted;
        public bool CanFinish => Complete || Phase == LabPhase.Cancelled;
        public const float DepressurizedToleranceMpa = 0.0001f;

        public void SetStudentInfo(string name, string group, string instructor)
        {
            if (ShutdownCompleted) return;
            StudentName = CleanText(name); StudentGroup = CleanText(group); Instructor = CleanText(instructor);
        }

        private static string CleanText(string value)
        {
            value = (value ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            return value.Length > 120 ? value.Substring(0, 120) : value;
        }

        private static bool Depressurized(float manifoldMpa, float sensorMpa)
        {
            return LabDefinition.Finite(manifoldMpa) && LabDefinition.Finite(sensorMpa) &&
                Mathf.Abs(manifoldMpa) <= DepressurizedToleranceMpa && Mathf.Abs(sensorMpa) <= DepressurizedToleranceMpa;
        }

        public void ObserveShutdownPressure(float manifoldMpa, float sensorMpa)
        {
            if (ShutdownCompleted || !ZeroChecked || Depressurized(manifoldMpa, sensorMpa)) return;
            ZeroChecked = false; ZeroCheckedUtc = null;
            Message = "После проверки нуля давление изменилось. Повторите сброс и проверку нуля";
        }

        public bool CheckFinalZero(float manifoldMpa, float sensorMpa, float reading, bool powered)
        {
            if (!CanFinish || ShutdownCompleted) return Reject("Проверка нуля выполняется после измерений или прерывания цикла");
            if (!ConnectionsReady || !powered) return Reject("Для проверки нуля подключите прибор и эталон, включите ИКСУ и откройте выбранный вентиль");
            if (!Depressurized(manifoldMpa, sensorMpa)) return Reject("Сбросьте давление или разрежение и в коллекторе, и в ветви прибора");
            if (!LabDefinition.Finite(reading)) return Reject("Некорректное показание при проверке нуля");
            ZeroReferenceMpa = manifoldMpa; ZeroReading = reading;
            ZeroChecked = true; ZeroCheckedUtc = DateTime.UtcNow;
            Message = ZeroWithinTolerance ? "Ноль проверен. Закройте вентиль, отключите соединения и выключите ИКСУ" :
                "Ноль прибора вне допуска — результат записан. Закройте вентиль, отключите соединения и выключите ИКСУ";
            return true;
        }

        public bool FinishShutdown(float manifoldMpa, float sensorMpa, bool powered)
        {
            if (ShutdownCompleted) return true;
            ObserveShutdownPressure(manifoldMpa, sensorMpa);
            if (!CanFinish || !ZeroChecked) return Reject("Сначала завершите измерения и выполните проверку нуля");
            if (!Depressurized(manifoldMpa, sensorMpa)) return Reject("Осталось давление в системе");
            if (PneumaticConnected || ReferenceConnected || SignalConnected || ValveOpen || powered)
                return Reject("Закройте выбранный вентиль, отключите шланг и кабели, выключите ИКСУ");
            if (string.IsNullOrWhiteSpace(StudentName) || string.IsNullOrWhiteSpace(StudentGroup))
                return Reject("Укажите ФИО студента и группу");
            ShutdownCompleted = true; FinishedUtc = DateTime.UtcNow;
            Message = Complete ? "Работа завершена. Протокол готов к печати" : "Оборудование отключено. Протокол незавершённой работы сохранён";
            return true;
        }

        public bool SetMode(LabMode mode)
        {
            if (!Enum.IsDefined(typeof(LabMode), mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            if (Phase != LabPhase.Preparation) return Reject("Режим выбирается до опробования. Начните новый цикл");
            Mode = mode;
            return true;
        }

        public void RegisterRejectedAction()
        {
            if (Mode == LabMode.Assessment && !ShutdownCompleted) RejectedActions++;
        }

        public void ConfirmIksuConfiguration(string description)
        {
            IksuConfiguration = description;
            ConfigurationVerified = true;
        }

        public bool SetFault(LabFault fault)
        {
            if (!Enum.IsDefined(typeof(LabFault), fault)) throw new ArgumentOutOfRangeException(nameof(fault));
            if (Phase != LabPhase.Preparation) return Reject("Неисправность выбирается до опробования. Начните новый цикл");
            Fault = fault;
            return true;
        }
        public bool ConnectionsReady => PneumaticConnected && ReferenceConnected && ValveOpen &&
            (Definition.Mechanical || SignalConnected && CorrectPolarity);
        public float Target => Phase == LabPhase.Hold ? Definition.HoldPressure :
            _rows.Count == 0 ? 0 : _rows[Mathf.Clamp(Index, 0, _rows.Count - 1)].Target;
        public float MaximumGamma
        {
            get { float max = 0; foreach (var row in _rows) max = Mathf.Max(max, row.Gamma(Definition.Span)); return max; }
        }
        public float MaximumVariation
        {
            get { float max = 0; foreach (var row in _rows) max = Mathf.Max(max, row.Variation(Definition.Span)); return max; }
        }
        public bool MeasuredCharacteristicsWithinTolerance =>
            Mathf.Max(MaximumGamma, MaximumVariation) <= Definition.Accuracy && (!ZeroChecked || ZeroWithinTolerance);

        public bool FinalConclusionReady
        {
            get
            {
                if (!Complete || !ShutdownCompleted || !ZeroChecked || HoldElapsed < Definition.HoldSeconds) return false;
                foreach (var row in _rows) if (!row.ForwardDone || !row.BackwardDone) return false;
                return true;
            }
        }

        public string Verdict => !Complete ? "НЕ ЗАВЕРШЕНО" : !FinalConclusionReady ?
            (MeasuredCharacteristicsWithinTolerance ? "ПРЕДВАРИТЕЛЬНО: характеристики в допуске" : "ПРЕДВАРИТЕЛЬНО: обнаружены отклонения") :
            MeasuredCharacteristicsWithinTolerance ? "ГОДЕН" : "НЕ ГОДЕН";

        public string VerdictExplanation
        {
            get
            {
                string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
                var text = new StringBuilder();
                if (!FinalConclusionReady)
                    text.AppendLine("Окончательное заключение пока не сформировано.");
                text.AppendLine(Complete ? "Полный прямой и обратный ход выполнены." : "Полный прямой и обратный ход ещё не завершены.");
                text.AppendLine("Непрерывная выдержка: " + F(HoldElapsed) + "/" + F(Definition.HoldSeconds) + " с.");
                if (Mode != LabMode.Assessment || FinalConclusionReady)
                {
                    string Check(float value) => value <= Definition.Accuracy ? "в допуске" : "ПРЕВЫШЕНИЕ допуска";
                    text.AppendLine("γmax = " + F(MaximumGamma) + " %; допуск " + F(Definition.Accuracy) + " % — " + Check(MaximumGamma) + (Complete ? "." : " (по записанным точкам)."));
                    if (Complete) text.AppendLine("βприв max = " + F(MaximumVariation) + " %; учебный допуск " + F(Definition.Accuracy) + " % — " + Check(MaximumVariation) + ".");
                    if (ZeroChecked)
                        text.AppendLine("Ноль: |" + F(ZeroReading) + "| " + Definition.Unit + "; допуск " + F(Definition.Span * Definition.Accuracy / 100f) + " " + Definition.Unit + " — " + (ZeroWithinTolerance ? "в допуске." : "вне допуска (ПРЕВЫШЕНИЕ)."));
                }
                if (!ZeroChecked) text.AppendLine("Проверка нуля не выполнена или утратила актуальность после изменения давления.");
                text.AppendLine(ShutdownCompleted ? "Сброс давления и безопасное отключение подтверждены." : "Сброс давления, отключение и завершение работы ещё не подтверждены.");
                text.Append("Заключение относится к учебным критериям тренажёра. βприв — учебная оценка; нормативная вариация требует одинаковых нагрузок двух ходов.");
                return text.ToString();
            }
        }
        public bool DifferentReferencePressures
        {
            get { foreach (var row in _rows) if (row.ForwardDone && row.BackwardDone && !row.MatchingReferences(Definition.Span)) return true; return false; }
        }

        public LabSession(LabDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            for (int i = 0; i < definition.PointCount; i++) _rows.Add(new LabObservation { Target = definition.Target(i) });
        }

        public void SetConnections(bool pneumatic, bool reference, bool signal, bool polarity, bool valve)
        {
            bool wasReady = ConnectionsReady;
            PneumaticConnected = pneumatic; ReferenceConnected = reference; SignalConnected = signal;
            CorrectPolarity = polarity; ValveOpen = valve;
            if (wasReady && !ConnectionsReady && Phase != LabPhase.Complete && Phase != LabPhase.Cancelled)
            {
                // Разрыв схемы требует повторного опробования и нового цикла.
                ClearMeasurements();
                Phase = LabPhase.Preparation;
                Message = "Схема разомкнута. Повторите опробование";
            }
        }

        public bool Prepare()
        {
            if (!ConnectionsReady) return Reject("Проверьте шланг, эталон, вентиль и токовую цепь");
            if (Phase != LabPhase.Preparation) return Reject("Подготовка уже выполнена");
            Phase = LabPhase.TrialPressure;
            AssemblyVerified = true;
            Message = "Опробование: поднимите давление до " + Definition.TrialPressure + " " + Definition.Unit;
            return true;
        }

        public bool SetTimeScale(float scale)
        {
            if (Phase == LabPhase.Forward || Phase == LabPhase.Hold || Phase == LabPhase.Backward || Complete)
                return Reject("Масштаб времени выбирается до начала измерений");
            if (scale != 1f && scale != 10f) return Reject("Доступны масштабы времени ×1 и ×10");
            TimeScale = scale; return true;
        }

        public void Observe(float pressure, float seconds, float passivePressureChange = 0f)
        {
            if (ShutdownCompleted) return;
            if (!LabDefinition.Finite(pressure) || !LabDefinition.Finite(seconds) || seconds < 0) return;
            Elapsed += seconds * TimeScale;
            // Естественный сброс не считается ошибочным движением регулировки.
            // Изменение давления самим студентом продолжает проверяться.
            if (_hasPressure && LabDefinition.Finite(passivePressureChange))
                _directionExtreme += passivePressureChange;
            if (ConnectionsReady)
            {
                if (Phase == LabPhase.TrialPressure && pressure >= Definition.TrialPressure - Definition.TargetTolerance)
                {
                    Phase = LabPhase.TrialZero; Message = "Опробование: плавно сбросьте давление до нуля";
                }
                else if (Phase == LabPhase.TrialZero && Mathf.Abs(pressure) <= Definition.ZeroTolerance)
                {
                    Phase = LabPhase.Ready; Message = "Опробование выполнено. Начните поверку на ИКСУ";
                }
                if (Phase == LabPhase.Hold)
                {
                    if (Mathf.Abs(pressure - Definition.HoldPressure) <= Definition.TargetTolerance)
                        HoldElapsed = Mathf.Min(Definition.HoldSeconds, HoldElapsed + seconds * TimeScale);
                    else HoldElapsed = 0;
                    if (HoldElapsed >= Definition.HoldSeconds)
                    {
                        Phase = LabPhase.Backward;
                        _directionExtreme = pressure;
                        _wrongDirection = false;
                        Message = "Выдержка выполнена. Обратный ход";
                    }
                }
                if (!TargetReached && _hasPressure && _rows[0].ForwardDone && Phase == LabPhase.Forward)
                {
                    _directionExtreme = Mathf.Max(_directionExtreme, pressure);
                    if (pressure < _directionExtreme - Definition.DirectionTolerance) _wrongDirection = true;
                }
                if (!TargetReached && _hasPressure && Phase == LabPhase.Backward)
                {
                    _directionExtreme = Mathf.Min(_directionExtreme, pressure);
                    if (pressure > _directionExtreme + Definition.DirectionTolerance) _wrongDirection = true;
                }
                ObserveTarget(pressure);
            }
            _lastPressure = pressure; _hasPressure = true;
        }

        public bool Begin()
        {
            if (!ConnectionsReady) return Reject("Схема не готова");
            if (Phase != LabPhase.Ready) return Reject("Сначала выполните опробование и сброс до нуля");
            ClearMeasurements(); Phase = LabPhase.Forward;
            _directionExtreme = _lastPressure; _wrongDirection = false;
            // Для 7.7 начальное движение к −85 кПа является подготовкой, а не прямым ходом.
            _hasPressure = false;
            _pointPrevious = _lastPressure; _hasPointPrevious = true;
            ObserveTarget(_lastPressure);
            Message = "Установите первую точку по эталону";
            return true;
        }

        public bool Record(float reference, float reading)
        {
            if (!ConnectionsReady) return Reject("Схема разомкнута");
            if (Phase != LabPhase.Forward && Phase != LabPhase.Backward)
                return Reject(Phase == LabPhase.Hold ? "Нужна непрерывная выдержка 5 минут при верхнем пределе" : "Поверка не находится в режиме записи точки");
            if (!LabDefinition.Finite(reference) || !LabDefinition.Finite(reading)) return Reject("Некорректное показание");
            ObserveTarget(reference);
            if (!TargetReached) return Reject("Сначала достигните текущей контрольной точки");
            if (_wrongDirection) return Reject("Нарушено направление хода. Начните цикл заново");
            var row = _rows[Index];
            if (Phase == LabPhase.Forward)
            {
                row.ReferenceForward = reference; row.ReadingForward = reading; row.ForwardDone = true; row.ForwardSeconds = Elapsed;
                if (++Index == _rows.Count)
                {
                    Index = _rows.Count - 1; Phase = LabPhase.Hold; HoldElapsed = 0;
                    Message = "Поднимите до паспортного верхнего предела и выдержите 5 минут";
                }
                else Message = "Точка записана. Следующая точка прямого хода";
            }
            else
            {
                row.ReferenceBackward = reference; row.ReadingBackward = reading; row.BackwardDone = true; row.BackwardSeconds = Elapsed;
                if (--Index < 0)
                {
                    Index = 0; Phase = LabPhase.Complete; Message = "Измерения завершены. " + Verdict + ". Выполните проверку нуля и безопасное отключение";
                }
                else Message = "Точка записана. Следующая точка обратного хода";
            }
            _directionExtreme = reference;
            TargetReached = false;
            _pointPrevious = reference; _hasPointPrevious = true;
            _hasPressure = true;
            return true;
        }

        public void Cancel(string reason = "Работа прервана пользователем")
        {
            if (!Complete && Phase != LabPhase.Cancelled)
            {
                CancellationReason = CleanText(reason);
                Phase = LabPhase.Cancelled;
                Message = "Цикл прерван: " + CancellationReason + ". Данные остаются в сеансе; выполните безопасное отключение";
                LogAction(Message);
            }
        }

        private void ClearMeasurements()
        {
            foreach (var row in _rows)
            {
                row.ForwardDone = row.BackwardDone = false;
                row.ReferenceForward = row.ReadingForward = row.ReferenceBackward = row.ReadingBackward = 0;
                row.ForwardSeconds = row.BackwardSeconds = 0;
            }
            Index = 0; HoldElapsed = 0; _wrongDirection = false;
            TargetReached = false; _hasPointPrevious = false;
        }

        private void ObserveTarget(float pressure)
        {
            if (Phase != LabPhase.Forward && Phase != LabPhase.Backward) return;
            if (!TargetReached && !_wrongDirection)
            {
                bool near = Mathf.Abs(pressure - Target) <= Definition.TargetTolerance;
                bool descending = Phase == LabPhase.Backward ||
                    (Index == 0 && !_rows[0].ForwardDone && Target < 0f);
                bool crossed = _hasPointPrevious && (descending
                    ? _pointPrevious >= Target && pressure <= Target
                    : _pointPrevious <= Target && pressure >= Target);
                if (near || crossed)
                {
                    TargetReached = true;
                    Message = "Точка " + Target + " " + Definition.Unit + " достигнута. Нажмите REC для записи";
                }
            }
            _pointPrevious = pressure; _hasPointPrevious = true;
        }

        public void LogAction(string message)
        {
            if (ActionLog.Count >= 100) ActionLog.RemoveAt(0);
            ActionLog.Add(Elapsed.ToString("0", CultureInfo.InvariantCulture) + " с · " + CleanText(message));
        }
        private bool Reject(string message) { RegisterRejectedAction(); Message = message; LogAction(message); return false; }

        public string ExportCsv()
        {
            var c = CultureInfo.InvariantCulture;
            string F(float value) => value.ToString("0.######", c);
            var sb = new StringBuilder();
            sb.AppendLine("Лабораторная;" + Definition.Number);
            sb.AppendLine("Режим;" + LabGuidance.ModeTitle(Mode));
            sb.AppendLine("Оценка действий студента;" + LabStudentAssessment.Score(this) + "/100");
            sb.AppendLine("Заключение студента;" + StudentConclusion);
            sb.AppendLine("Вариация;Учебная приведённая оценка по разности погрешностей относительно эталона");
            sb.AppendLine("Выполнение процедуры;" + (WorkCompleted ? "ВЫПОЛНЕНО" : "НЕ ЗАВЕРШЕНО"));
            string Csv(string value) => "\"" + ((value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0) ? "'" : "") + value.Replace("\"", "\"\"") + "\"";
            sb.AppendLine("Студент;" + Csv(StudentName)); sb.AppendLine("Группа;" + Csv(StudentGroup));
            sb.AppendLine("Преподаватель;" + Csv(Instructor));
            sb.AppendLine("Измерения завершены;" + (Complete ? "ДА" : "НЕТ"));
            sb.AppendLine("Оборудование отключено;" + (ShutdownCompleted ? "ДА" : "НЕТ"));
            sb.AppendLine("Ноль проверен;" + (ZeroChecked ? "ДА" : "НЕТ"));
            sb.AppendLine("Эталон при проверке нуля МПа;" + (ZeroChecked ? F(ZeroReferenceMpa) : ""));
            sb.AppendLine("Прибор при проверке нуля " + Definition.Unit + ";" + (ZeroChecked ? F(ZeroReading) : ""));
            sb.AppendLine("Ноль в допуске;" + (ZeroChecked ? (ZeroWithinTolerance ? "ДА" : "НЕТ") : "НЕ ПРОВЕРЕН"));
            sb.AppendLine("Проверка нуля UTC;" + (ZeroCheckedUtc.HasValue ? ZeroCheckedUtc.Value.ToString("O", c) : ""));
            sb.AppendLine("Окончание UTC;" + (FinishedUtc.HasValue ? FinishedUtc.Value.ToString("O", c) : ""));
            sb.AppendLine("Отклонённых действий;" + RejectedActions);
            sb.AppendLine("Настройка ИКСУ при запуске;" + IksuConfiguration);
            sb.AppendLine("Прибор;" + Definition.Instrument);
            sb.AppendLine("Учебное состояние;" + (Mode == LabMode.Assessment && !ShutdownCompleted ? "Скрыто до завершения" : LabFaultModel.Title(Fault)));
            if (Mode != LabMode.Assessment || ShutdownCompleted)
            {
            sb.AppendLine("Модель неисправности;" + LabFaultModel.Description(Fault));
            sb.AppendLine("Добавленное смещение нуля " + Definition.Unit + ";" + F(Fault == LabFault.ZeroShift ? Definition.Span * 2 * Definition.Accuracy / 100 : 0));
            sb.AppendLine("Ошибка чувствительности %;" + F(Fault == LabFault.SpanError ? 2 * Definition.Accuracy : 0));
            sb.AppendLine("Заданная вариация % диапазона;" + F(Fault == LabFault.HighVariation ? 1.3f * Definition.Accuracy : 0));
            }
            sb.AppendLine("Источник;Маршалов 2023, с. " + Definition.SourcePages);
            sb.AppendLine("Начало UTC;" + StartedUtc.ToString("O", c));
            sb.AppendLine("Единица;" + Definition.Unit);
            sb.AppendLine("НПИ;" + F(Definition.Lower)); sb.AppendLine("ВПИ;" + F(Definition.Upper));
            sb.AppendLine("Допуск %;" + F(Definition.Accuracy));
            sb.AppendLine("Время учебное;×" + F(TimeScale));
            sb.AppendLine("Выдержка с;" + F(HoldElapsed));
            sb.AppendLine("Знак ошибки;Эталон минус показание");
            sb.AppendLine("Этап;" + Phase); sb.AppendLine("Заключение;" + (Mode == LabMode.Assessment && !ShutdownCompleted ? "Сформулируйте заключение" : Verdict));
            sb.AppendLine("Статус заключения;" + (FinalConclusionReady ? "ИТОГОВОЕ УЧЕБНОЕ" : "ПРЕДВАРИТЕЛЬНОЕ"));
            sb.AppendLine("Обоснование заключения;" + Csv(VerdictExplanation.Replace('\r', ' ').Replace('\n', ' ')));
            sb.AppendLine("Точка;Эталон прямой;Прибор прямой;Ошибка прямая;Эталон обратный;Прибор обратный;Ошибка обратная;Вариация %;Погрешность %;Время прямое с;Время обратное с");
            foreach (var row in _rows)
            {
                sb.Append(F(row.Target)).Append(';');
                sb.Append(row.ForwardDone ? F(row.ReferenceForward) + ";" + F(row.ReadingForward) + ";" + F(row.ErrorForward) : ";;").Append(';');
                sb.Append(row.BackwardDone ? F(row.ReferenceBackward) + ";" + F(row.ReadingBackward) + ";" + F(row.ErrorBackward) : ";;").Append(';');
                sb.Append(row.ForwardDone && row.BackwardDone ? F(row.Variation(Definition.Span)) : "").Append(';');
                sb.Append(row.ForwardDone || row.BackwardDone ? F(row.Gamma(Definition.Span)) : "").Append(';');
                sb.Append(row.ForwardDone ? row.ForwardSeconds.ToString("0.###", c) : "").Append(';');
                sb.AppendLine(row.BackwardDone ? row.BackwardSeconds.ToString("0.###", c) : "");
            }
            sb.AppendLine("Максимальная погрешность %;" + F(MaximumGamma));
            sb.AppendLine("Максимальная приведённая учебная вариация %;" + F(MaximumVariation));
            sb.AppendLine("Причина прерывания;" + Csv(CancellationReason));
            sb.AppendLine("Журнал действий");
            foreach (var action in ActionLog) sb.AppendLine(Csv(action));
            return sb.ToString();
        }

        public LabSessionSnapshot Capture()
        {
            return new LabSessionSnapshot
            {
                Kind = Definition.Kind, Phase = Phase, Index = Index, Rejected = RejectedActions,
                Hold = HoldElapsed, Scale = TimeScale, Elapsed = Elapsed, LastPressure = _lastPressure,
                Extreme = _directionExtreme, PointPrevious = _pointPrevious, HasPressure = _hasPressure,
                WrongDirection = _wrongDirection, HasPointPrevious = _hasPointPrevious, TargetReached = TargetReached,
                Air = PneumaticConnected, Reference = ReferenceConnected, Signal = SignalConnected,
                Polarity = CorrectPolarity, Valve = ValveOpen, Fault = Fault, Mode = Mode,
                ZeroChecked = ZeroChecked, ZeroReference = ZeroReferenceMpa, ZeroReading = ZeroReading,
                Shutdown = ShutdownCompleted, Assembly = AssemblyVerified, Configuration = ConfigurationVerified,
                Started = StartedUtc.ToString("O"), Finished = FinishedUtc?.ToString("O"), ZeroTime = ZeroCheckedUtc?.ToString("O"),
                Student = StudentName, Group = StudentGroup, Instructor = Instructor, Conclusion = StudentConclusion,
                Iksu = IksuConfiguration, Message = Message, Cancellation = CancellationReason,
                Rows = _rows.ConvertAll(r => JsonUtility.FromJson<LabObservation>(JsonUtility.ToJson(r))), Log = new List<string>(ActionLog)
            };
        }

        public static LabSession Restore(LabSessionSnapshot data)
        {
            if (data == null || data.Version != 1 || !Enum.IsDefined(typeof(LabKind), data.Kind) ||
                !Enum.IsDefined(typeof(LabPhase), data.Phase) || !Enum.IsDefined(typeof(LabMode), data.Mode) ||
                !Enum.IsDefined(typeof(LabFault), data.Fault)) throw new ArgumentException("Повреждённое состояние ЛР");
            var s = new LabSession(LabDefinition.Get(data.Kind));
            if (data.Rows == null || data.Rows.Count != s._rows.Count || data.Index < 0 || data.Index >= s._rows.Count ||
                (data.Scale != 1 && data.Scale != 10) || !LabDefinition.Finite(data.Hold) || data.Hold < 0 ||
                !LabDefinition.Finite(data.ZeroReference) || !LabDefinition.Finite(data.ZeroReading) ||
                !LabDefinition.Finite(data.LastPressure) || !LabDefinition.Finite(data.Extreme) ||
                !LabDefinition.Finite(data.PointPrevious) || data.Rejected < 0 || double.IsNaN(data.Elapsed) || double.IsInfinity(data.Elapsed) || data.Elapsed < 0)
                throw new ArgumentException("Некорректные параметры сеанса");
            for (int i = 0; i < data.Rows.Count; i++)
            {
                var r = data.Rows[i];
                if (r == null || r.Target != s._rows[i].Target || !LabDefinition.Finite(r.ReferenceForward) ||
                    !LabDefinition.Finite(r.ReadingForward) || !LabDefinition.Finite(r.ReferenceBackward) || !LabDefinition.Finite(r.ReadingBackward))
                    throw new ArgumentException("Повреждены результаты измерений");
            }
            s._rows.Clear(); s._rows.AddRange(data.Rows.ConvertAll(r => JsonUtility.FromJson<LabObservation>(JsonUtility.ToJson(r))));
            s.Phase = data.Phase; s.Index = data.Index; s.RejectedActions = data.Rejected;
            s.HoldElapsed = data.Phase == LabPhase.Hold ? 0 : data.Hold;
            s.TimeScale = data.Scale; s.Elapsed = data.Elapsed;
            s._lastPressure = data.LastPressure; s._directionExtreme = data.Extreme; s._pointPrevious = data.PointPrevious;
            s._hasPressure = data.HasPressure; s._wrongDirection = data.WrongDirection; s._hasPointPrevious = data.HasPointPrevious;
            s.TargetReached = data.TargetReached; s.PneumaticConnected = data.Air; s.ReferenceConnected = data.Reference;
            s.SignalConnected = data.Signal; s.CorrectPolarity = data.Polarity; s.ValveOpen = data.Valve;
            s.Mode = data.Mode; s.Fault = data.Fault; s.ZeroChecked = data.ZeroChecked;
            s.ZeroReferenceMpa = data.ZeroReference; s.ZeroReading = data.ZeroReading; s.ShutdownCompleted = data.Shutdown;
            s.AssemblyVerified = data.Assembly; s.ConfigurationVerified = data.Configuration;
            s.StudentName = CleanText(data.Student); s.StudentGroup = CleanText(data.Group); s.Instructor = CleanText(data.Instructor);
            s.StudentConclusion = CleanText(data.Conclusion); s.IksuConfiguration = data.Iksu ?? "Не подтверждена";
            s.CancellationReason = data.Cancellation ?? "";
            if (DateTime.TryParse(data.Started, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started)) s.StartedUtc = started;
            if (DateTime.TryParse(data.Finished, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var finished)) s.FinishedUtc = finished;
            if (DateTime.TryParse(data.ZeroTime, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var zero)) s.ZeroCheckedUtc = zero;
            s.Message = data.Phase == LabPhase.Hold ? "Сеанс восстановлен. Непрерывную выдержку нужно выполнить заново" : "Сеанс восстановлен. Продолжите с текущего шага";
            if (data.Log != null) s.ActionLog.AddRange(data.Log);
            return s;
        }
    }
}
