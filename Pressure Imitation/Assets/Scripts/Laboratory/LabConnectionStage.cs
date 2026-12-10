namespace Laboratory
{
    public enum LabConnectionAction { None, Assemble, Disconnect }

    public static class LabConnectionStage
    {
        public static LabConnectionAction Action(LabSession session, bool depressurized)
        {
            if (session == null || session.ShutdownCompleted) return LabConnectionAction.None;
            bool missing = !session.PneumaticConnected || !session.ReferenceConnected ||
                !session.Definition.Mechanical && !session.SignalConnected;
            if (session.Phase == LabPhase.Preparation) return missing ? LabConnectionAction.Assemble : LabConnectionAction.None;
            if (!session.CanFinish || !depressurized) return LabConnectionAction.None;
            if (!session.ZeroChecked && missing) return LabConnectionAction.Assemble;
            return session.ZeroChecked && !session.ValveOpen && (session.PneumaticConnected || session.ReferenceConnected ||
                !session.Definition.Mechanical && session.SignalConnected) ? LabConnectionAction.Disconnect : LabConnectionAction.None;
        }

        public static bool IsRelevant(LabSession session, LabPortKind kind, LabPortKind? pending, bool depressurized)
        {
            var action = Action(session, depressurized);
            if (action == LabConnectionAction.None) return false;
            if (session.Definition.Mechanical && (kind == LabPortKind.Sensor || kind == LabPortKind.Current)) return false;
            bool air = kind == LabPortKind.Pump || kind == LabPortKind.Collector;
            bool reference = kind == LabPortKind.Reference || kind == LabPortKind.Interface;
            bool connected = air ? session.PneumaticConnected : reference ? session.ReferenceConnected : session.SignalConnected;
            if (action == LabConnectionAction.Disconnect)
            {
                if (!connected) return false;
                if (session.Mode == LabMode.Assessment) return true;
                if (!session.Definition.Mechanical && session.SignalConnected) return !air && !reference;
                return session.ReferenceConnected ? reference : air;
            }
            if (connected) return false;
            if (session.Mode == LabMode.Assessment) return true;
            if (pending.HasValue) return pending.Value == kind || LabConnectionPorts.Compatible(pending.Value, kind);
            if (!session.PneumaticConnected) return air;
            return !session.ReferenceConnected ? reference : !air && !reference;
        }
    }
}
