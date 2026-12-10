namespace Laboratory
{
    public static class LabTestControls
    {
        public static bool Enabled => true;

        public static bool SkipToCompletion(LabSession session)
        {
            if (!Enabled || session == null || session.CanFinish || session.ShutdownCompleted) return false;
            session.Cancel("Демонстрационный пропуск оставшейся части работы");
            return true;
        }

        public static bool TryGetPressure(LabSession session, out float pressureMpa)
        {
            pressureMpa = 0;
            if (session == null || session.ShutdownCompleted) return false;
            var d = session.Definition;
            float target;
            switch (session.Phase)
            {
                case LabPhase.Preparation:
                case LabPhase.TrialPressure: target = d.TrialPressure; break;
                case LabPhase.TrialZero:
                case LabPhase.Complete:
                case LabPhase.Cancelled: target = 0; break;
                case LabPhase.Hold: target = d.HoldPressure; break;
                case LabPhase.Ready: target = d.Target(0); break;
                case LabPhase.Forward:
                case LabPhase.Backward: target = session.Target; break;
                default: return false;
            }
            pressureMpa = LabDefinition.Convert(target, d.Unit, "МПа");
            return true;
        }
    }
}
