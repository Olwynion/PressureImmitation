namespace Laboratory.Tests
{
    using NUnit.Framework;

    public sealed class TestGuidanceTransitions
    {
        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void TwoKgfDuringTrialAdvancesToZeroAndDoesNotSkipZeroCheck(LabKind kind)
        {
            var s = new LabSession(LabDefinition.Get(kind));
            s.SetConnections(true, true, true, true, true);
            Assert.IsTrue(s.Prepare());
            float pressure = LabDefinition.Convert(2f, "кгс/см²", s.Definition.Unit);
            s.Observe(pressure, 1);
            Assert.AreEqual(LabPhase.TrialZero, s.Phase);
            StringAssert.Contains("Сбросьте давление до нуля", LabGuidance.Next(s, false, true));
            s.Observe(0, 1);
            Assert.AreEqual(LabPhase.Ready, s.Phase);
        }
    }
}
