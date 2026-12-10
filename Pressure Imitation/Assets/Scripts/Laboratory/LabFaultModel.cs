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

        public static float Reading(LabDefinition definition, LabFault fault, float pressure, bool backward, float sampleTime = 0f)
        {
            float error;
            if (fault == LabFault.HighVariation)
            {
                error = definition.Span * (0.001f + (backward ? 1f : -1f) * 0.65f * definition.Accuracy / 100f);
            }
            else
            {
                float phase = 0.37f + (int)definition.Kind * 0.61f;
                float position = pressure / definition.Span;
                error = definition.Span * (0.00065f + 0.00085f * Mathf.Sin(position * Mathf.PI + phase));
                if (backward) error += definition.Span * (0.00065f + 0.00035f * Mathf.Cos(position * 5.3f + phase));
                switch (fault)
                {
                    case LabFault.Healthy: break;
                    case LabFault.ZeroShift: error += definition.Span * 2f * definition.Accuracy / 100f; break;
                    case LabFault.SpanError: error += (pressure - definition.Lower) * 2f * definition.Accuracy / 100f; break;
                    default: throw new ArgumentOutOfRangeException(nameof(fault));
                }
            }
            // Плавный ограниченный шум; одинаковое время даёт одно показание во всех представлениях.
            float seed = 0.73f + (int)definition.Kind * 1.91f;
            float noise = definition.Span * 0.00012f * (0.6f * Mathf.Sin(sampleTime * 2.17f + seed) + 0.4f * Mathf.Sin(sampleTime * 5.31f + seed * 2.3f));
            float reading = pressure + error + noise;
            return definition.Mechanical ? Mathf.Clamp(Mathf.Round(reading * 100f) / 100f, definition.Lower, definition.Upper) : reading;
        }
    }
}
