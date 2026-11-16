namespace Laboratory
{
    using System;
    using UnityEngine;

    public enum LabFault { Healthy, ZeroShift, SpanError, HighVariation }

    public static class LabFaultModel
    {
        public static string Title(LabFault fault)
        {
            switch (fault)
            {
                case LabFault.Healthy: return "Исправный прибор";
                case LabFault.ZeroShift: return "Смещение нуля";
                case LabFault.SpanError: return "Ошибка диапазона";
                case LabFault.HighVariation: return "Повышенная вариация";
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        }

        public static string Description(LabFault fault)
        {
            switch (fault)
            {
                case LabFault.Healthy: return "Небольшая воспроизводимая погрешность и гистерезис в пределах допуска.";
                case LabFault.ZeroShift: return "Постоянное смещение показания: +2 допуска, выраженных в единицах давления.";
                case LabFault.SpanError: return "Ошибка чувствительности: +2 допуска в процентах. Неподвижная точка — нижний предел диапазона.";
                case LabFault.HighVariation: return "Различие прямого и обратного хода: 1,3 допуска. Неисправность определяется по вариации.";
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        }

        public static float Reading(LabDefinition definition, LabFault fault, float pressure, bool backward)
        {
            float error;
            if (fault == LabFault.HighVariation)
            {
                error = definition.Span * (0.001f + (backward ? 1f : -1f) * 0.65f * definition.Accuracy / 100f);
            }
            else
            {
                error = definition.Span * (0.001f + 0.001f * Mathf.Sin(pressure / definition.Span * Mathf.PI));
                if (backward) error += definition.Span * 0.001f;
                switch (fault)
                {
                    case LabFault.Healthy: break;
                    case LabFault.ZeroShift: error += definition.Span * 2f * definition.Accuracy / 100f; break;
                    case LabFault.SpanError: error += (pressure - definition.Lower) * 2f * definition.Accuracy / 100f; break;
                    default: throw new ArgumentOutOfRangeException(nameof(fault));
                }
            }
            float reading = pressure + error;
            return definition.Mechanical ? Mathf.Clamp(Mathf.Round(reading * 100f) / 100f, definition.Lower, definition.Upper) : reading;
        }
    }
}
