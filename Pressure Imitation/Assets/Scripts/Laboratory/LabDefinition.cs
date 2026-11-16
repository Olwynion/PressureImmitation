namespace Laboratory
{
    using System;

    public enum LabKind { Manometer75, Pressure76, Vacuum77 }
    public enum LabPhase { Preparation, TrialPressure, TrialZero, Ready, Forward, Hold, Backward, Complete, Cancelled }

    public sealed class LabDefinition
    {
        public LabKind Kind { get; }
        public string Number { get; }
        public string Title { get; }
        public string Instrument { get; }
        public string Unit { get; }
        public string ReferenceUnit => Kind == LabKind.Vacuum77 ? "кПа" : "МПа";
        public string Reference => Kind == LabKind.Vacuum77 ? "ПДЭ-010/ДИВ-350" : "ПДЭ-010/ДИ-160";
        public bool Mechanical => Kind == LabKind.Manometer75;
        public float Lower { get; }
        public float Upper { get; }
        public float Span => Upper - Lower;
        public float Accuracy { get; }
        public float TrialPressure { get; }
        public float HoldPressure => Upper;
        public float HoldSeconds => 300f;
        public string SourcePages { get; }
        private readonly float[] _targets;
        public int PointCount => _targets.Length;
        public float Target(int index) => _targets[index];
        public float TargetTolerance => Span * (Mechanical ? 0.005f : 0.002f);
        public float DirectionTolerance => Span * 0.0005f;
        public float ZeroTolerance => Span * 0.001f;

        private LabDefinition(LabKind kind, string number, string title, string instrument, string unit,
            float lower, float upper, float accuracy, float trial, string pages, params float[] targets)
        {
            Kind = kind; Number = number; Title = title; Instrument = instrument; Unit = unit;
            Lower = lower; Upper = upper; Accuracy = accuracy; TrialPressure = trial;
            SourcePages = pages; _targets = targets;
        }

        public static LabDefinition Get(LabKind kind)
        {
            switch (kind)
            {
                case LabKind.Manometer75:
                    return new LabDefinition(kind, "7.5", "Поверка манометра избыточного давления", "МП4-УУ2", "кгс/см²",
                        0, 6, 1.5f, 1, "118–124", 0, 0.5f, 1, 1.5f, 2, 2.5f, 3, 3.5f, 4);
                case LabKind.Pressure76:
                    return new LabDefinition(kind, "7.6", "Поверка преобразователя избыточного давления", "АИР-10/М1-ДИ-1160", "кгс/см²",
                        0, 6, 0.8f, 1, "124–130", 0, 1, 2, 3, 4, 5, 6);
                case LabKind.Vacuum77:
                    return new LabDefinition(kind, "7.7", "Поверка преобразователя избыточного давления-разрежения", "АИР-20/М2-ДИВ-355", "кПа",
                        -100, 150, 0.5f, 50, "130–137", -85, -50, 0, 50, 100, 150);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public static float Convert(float value, string from, string to)
        {
            return value * MpaPerUnit(from) / MpaPerUnit(to);
        }

        private static float MpaPerUnit(string unit)
        {
            switch (unit)
            {
                case "МПа": return 1f;
                case "кПа": return 0.001f;
                case "Па": return 0.000001f;
                case "кгс/см²": case "кгс/см2": return 0.0980665f;
                case "Bar": case "bar": case "бар": return 0.1f;
                case "кгс/м²": return 0.00000980665f;
                case "мм.рт.ст.": return 0.000133322387f;
                case "Psi": case "psi": return 0.006894757f;
                default: throw new ArgumentException("Неизвестная единица давления: " + unit);
            }
        }

        public static float CurrentFromPressure(float pressure, float lower, float upper, string signal)
        {
            SignalRange(signal, out float start, out float end);
            if (!(upper > lower)) throw new ArgumentException("Неверный диапазон давления");
            return start + (pressure - lower) / (upper - lower) * (end - start);
        }

        public static float PressureFromCurrent(float current, float lower, float upper, string signal)
        {
            SignalRange(signal, out float start, out float end);
            if (!(upper > lower)) throw new ArgumentException("Неверный диапазон давления");
            return lower + (current - start) / (end - start) * (upper - lower);
        }

        private static void SignalRange(string signal, out float start, out float end)
        {
            start = 0; end = 20;
            switch (signal)
            {
                case "4-20 мА": start = 4; break;
                case "0-20 мА": break;
                case "0-5 мА": end = 5; break;
                default: throw new ArgumentException("Неподдерживаемый токовый сигнал: " + signal);
            }
        }
    }
}
