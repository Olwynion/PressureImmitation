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
        public float Variation(float span) => ForwardDone && BackwardDone ? Mathf.Abs(ReadingForward - ReadingBackward) / span * 100f : 0;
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
        public DateTime StartedUtc { get; } = DateTime.UtcNow;
        public bool PneumaticConnected { get; private set; }
        public bool ReferenceConnected { get; private set; }
        public bool SignalConnected { get; private set; }
        public bool CorrectPolarity { get; private set; } = true;
        public bool ValveOpen { get; private set; }
        public string Message { get; private set; } = "Подготовьте подключение и откройте нужную линию";
        private float _lastPressure, _directionExtreme;
        private bool _hasPressure, _wrongDirection;
        public bool Complete => Phase == LabPhase.Complete;
        public bool IsBackward => Phase == LabPhase.Backward;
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
        public string Verdict => !Complete ? "НЕ ЗАВЕРШЕНО" :
            Mathf.Max(MaximumGamma, MaximumVariation) <= Definition.Accuracy ? "ГОДЕН" : "НЕ ГОДЕН";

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

        public void Observe(float pressure, float seconds)
        {
            if (!LabDefinition.Finite(pressure) || !LabDefinition.Finite(seconds) || seconds < 0) return;
            Elapsed += seconds * TimeScale;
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
                if (_hasPressure && _rows[0].ForwardDone && Phase == LabPhase.Forward)
                {
                    _directionExtreme = Mathf.Max(_directionExtreme, pressure);
                    if (pressure < _directionExtreme - Definition.DirectionTolerance) _wrongDirection = true;
                }
                if (_hasPressure && Phase == LabPhase.Backward)
                {
                    _directionExtreme = Mathf.Min(_directionExtreme, pressure);
                    if (pressure > _directionExtreme + Definition.DirectionTolerance) _wrongDirection = true;
                }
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
            Message = "Установите первую точку по эталону";
            return true;
        }

        public bool Record(float reference, float reading)
        {
            if (!ConnectionsReady) return Reject("Схема разомкнута");
            if (Phase != LabPhase.Forward && Phase != LabPhase.Backward)
                return Reject(Phase == LabPhase.Hold ? "Нужна непрерывная выдержка 5 минут при верхнем пределе" : "Поверка не находится в режиме записи точки");
            if (!LabDefinition.Finite(reference) || !LabDefinition.Finite(reading)) return Reject("Некорректное показание");
            if (Mathf.Abs(reference - Target) > Definition.TargetTolerance) return Reject("Доведите давление до заданной точки");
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
                    Index = 0; Phase = LabPhase.Complete; Message = "Поверка завершена: " + Verdict;
                }
                else Message = "Точка записана. Следующая точка обратного хода";
            }
            _directionExtreme = reference;
            _hasPressure = true;
            return true;
        }

        public void Cancel()
        {
            if (!Complete) { Phase = LabPhase.Cancelled; Message = "Цикл прерван. Протокол сохранён как незавершённый"; }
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
        }

        private bool Reject(string message) { Message = message; return false; }

        public string ExportCsv()
        {
            var c = CultureInfo.InvariantCulture;
            string F(float value) => value.ToString("0.######", c);
            var sb = new StringBuilder();
            sb.AppendLine("Лабораторная;" + Definition.Number);
            sb.AppendLine("Прибор;" + Definition.Instrument);
            sb.AppendLine("Источник;Маршалов 2023, с. " + Definition.SourcePages);
            sb.AppendLine("Начало UTC;" + StartedUtc.ToString("O", c));
            sb.AppendLine("Единица;" + Definition.Unit);
            sb.AppendLine("НПИ;" + F(Definition.Lower)); sb.AppendLine("ВПИ;" + F(Definition.Upper));
            sb.AppendLine("Допуск %;" + F(Definition.Accuracy));
            sb.AppendLine("Время учебное;×" + F(TimeScale));
            sb.AppendLine("Выдержка с;" + F(HoldElapsed));
            sb.AppendLine("Знак ошибки;Эталон минус показание");
            sb.AppendLine("Этап;" + Phase); sb.AppendLine("Заключение;" + Verdict);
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
            sb.AppendLine("Максимальная вариация %;" + F(MaximumVariation));
            return sb.ToString();
        }
    }
}
