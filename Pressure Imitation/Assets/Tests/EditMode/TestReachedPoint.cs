namespace Laboratory.Tests
{
    using NUnit.Framework;

    public sealed class TestReachedPoint
    {
        private static LabSession Ready(LabKind kind)
        {
            var s = new LabSession(LabDefinition.Get(kind));
            s.SetConnections(true, true, true, true, true); s.Prepare();
            s.Observe(s.Definition.TrialPressure, 1); s.Observe(0, 1); s.Begin();
            return s;
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void CrossingThenDriftingKeepsPointAvailableUntilRec(LabKind kind)
        {
            var s = Ready(kind); var d = s.Definition;
            s.Observe(d.Target(0), 1); Assert.IsTrue(s.Record(d.Target(0), d.Target(0)));
            float target = d.Target(1);
            s.Observe(target - d.TargetTolerance * 4, 1);
            Assert.IsFalse(s.TargetReached);
            s.Observe(target + d.TargetTolerance * 4, 1);
            Assert.IsTrue(s.TargetReached); Assert.AreEqual(1, s.Index);
            float actual = target - d.TargetTolerance * 2;
            s.Observe(actual, 1);
            Assert.IsTrue(s.TargetReached); Assert.IsFalse(s.DirectionViolated);
            Assert.IsTrue(s.Record(actual, actual + .001f));
            Assert.AreEqual(actual, s.Rows[1].ReferenceForward);
            Assert.AreEqual(actual + .001f, s.Rows[1].ReadingForward);
            Assert.AreEqual(2, s.Index); Assert.IsFalse(s.TargetReached);
            Assert.IsFalse(s.Record(actual, actual), "Повторный REC не должен пропускать следующую точку");
        }

        [Test]
        public void VacuumFirstPointCanBeReachedByDescendingAcrossIt()
        {
            var s = Ready(LabKind.Vacuum77);
            s.Observe(-84, 1); Assert.IsFalse(s.TargetReached);
            s.Observe(-86, 1); Assert.IsTrue(s.TargetReached);
            s.Observe(-84, 1); Assert.IsTrue(s.Record(-84, -83.9f));
        }

        [Test]
        public void DisconnectClearsReachedState()
        {
            var s = Ready(LabKind.Pressure76); Assert.IsTrue(s.TargetReached);
            s.SetConnections(true, false, true, true, true);
            Assert.IsFalse(s.TargetReached); Assert.AreEqual(LabPhase.Preparation, s.Phase);
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void BackwardPointAlsoStaysReachedUntilRec(LabKind kind)
        {
            var s = Ready(kind); var d = s.Definition;
            for (int i = 0; i < d.PointCount; i++) Assert.IsTrue(s.Record(d.Target(i), d.Target(i)));
            s.Observe(d.HoldPressure, 300);
            s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, s.Target));
            int row = s.Index; float target = s.Target;
            s.Observe(target + d.TargetTolerance * 4, 1); Assert.IsFalse(s.TargetReached);
            s.Observe(target - d.TargetTolerance * 4, 1); Assert.IsTrue(s.TargetReached);
            float actual = target + d.TargetTolerance * 2;
            s.Observe(actual, 1); Assert.IsTrue(s.Record(actual, actual));
            Assert.AreEqual(actual, s.Rows[row].ReferenceBackward);
            Assert.IsFalse(s.TargetReached);
        }
    }
}
