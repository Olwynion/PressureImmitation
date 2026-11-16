namespace Laboratory.Tests
{
    using NUnit.Framework;

    public sealed class TestLabTestControls
    {
        [Test]
        public void MissingSessionCannotBeAdvanced()
        {
            Assert.IsFalse(LabTestControls.TryGetPressure(null, out _));
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void TestPressureFollowsCurrentProcedureWithoutRecordingOrSkippingHold(LabKind kind)
        {
            var d = LabDefinition.Get(kind); var s = new LabSession(d);
            void Expected(float value)
            {
                var phase = s.Phase; int index = s.Index;
                Assert.IsTrue(LabTestControls.TryGetPressure(s, out float p));
                Assert.AreEqual(LabDefinition.Convert(value, d.Unit, "МПа"), p, .000001f);
                Assert.AreEqual(phase, s.Phase); Assert.AreEqual(index, s.Index);
            }
            Expected(d.TrialPressure);
            s.SetConnections(true, true, true, true, true); Assert.IsTrue(s.Prepare()); Expected(d.TrialPressure);
            s.Observe(d.TrialPressure, 1); Expected(0); s.Observe(0, 1); Expected(d.Target(0)); Assert.IsTrue(s.Begin());
            for (int i = 0; i < d.PointCount; i++) { Expected(s.Target); s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, s.Target)); }
            Expected(d.HoldPressure); Assert.AreEqual(LabPhase.Hold, s.Phase); Assert.IsFalse(s.Record(d.HoldPressure, d.HoldPressure));
            s.Observe(d.HoldPressure, 300);
            for (int i = 0; i < d.PointCount; i++) { Expected(s.Target); s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, s.Target)); }
            Expected(0);
        }
    }
}
