namespace Laboratory
{
    using System;
    using System.Collections.Generic;

    [Serializable]
    public sealed class LabSessionSnapshot
    {
        public int Version = 1;
        public LabKind Kind;
        public LabPhase Phase;
        public int Index, Rejected;
        public float Hold, Scale, LastPressure, Extreme, PointPrevious;
        public double Elapsed;
        public bool Air, Reference, Signal, Polarity, Valve, ZeroChecked, Shutdown, TargetReached;
        public bool HasPressure, WrongDirection, HasPointPrevious, Assembly, Configuration;
        public float ZeroReference, ZeroReading;
        public LabMode Mode;
        public LabFault Fault;
        public string Started, Finished, ZeroTime, Student, Group, Instructor, Conclusion, Iksu, Message, Cancellation;
        public List<LabObservation> Rows;
        public List<string> Log;
    }
}
