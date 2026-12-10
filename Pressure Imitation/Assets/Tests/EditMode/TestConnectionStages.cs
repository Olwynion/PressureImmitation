namespace Laboratory.Tests
{
    using System;
    using NUnit.Framework;

    public sealed class TestConnectionStages
    {
        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void LearningShowsOnlyThePairCurrentlyNeededForAssembly(LabKind kind)
        {
            var s = new LabSession(LabDefinition.Get(kind));
            Assert.IsTrue(LabConnectionStage.IsRelevant(s, LabPortKind.Pump, null, true));
            Assert.IsFalse(LabConnectionStage.IsRelevant(s, LabPortKind.Interface, null, true));
            s.SetConnections(true, false, false, true, false);
            Assert.IsFalse(LabConnectionStage.IsRelevant(s, LabPortKind.Pump, null, true));
            Assert.IsTrue(LabConnectionStage.IsRelevant(s, LabPortKind.Interface, null, true));
            s.SetConnections(true, true, false, true, false);
            Assert.AreEqual(!s.Definition.Mechanical, LabConnectionStage.IsRelevant(s, LabPortKind.Current, null, true));
        }

        [TestCase(LabPhase.TrialPressure)]
        [TestCase(LabPhase.TrialZero)]
        [TestCase(LabPhase.Ready)]
        [TestCase(LabPhase.Forward)]
        [TestCase(LabPhase.Hold)]
        [TestCase(LabPhase.Backward)]
        public void WorkingPhasesNeverExposeConnectionTargets(LabPhase phase)
        {
            foreach (LabKind kind in Enum.GetValues(typeof(LabKind)))
            foreach (LabMode mode in Enum.GetValues(typeof(LabMode)))
            {
                var original = new LabSession(LabDefinition.Get(kind));
                original.SetMode(mode); original.SetConnections(true, true, true, true, true);
                var snapshot = original.Capture(); snapshot.Phase = phase;
                var s = LabSession.Restore(snapshot);
                Assert.AreEqual(LabConnectionAction.None, LabConnectionStage.Action(s, true));
                foreach (LabPortKind port in Enum.GetValues(typeof(LabPortKind)))
                    Assert.IsFalse(LabConnectionStage.IsRelevant(s, port, LabPortKind.Pump, true));
            }
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void DisconnectionAppearsOnlyAfterPressureZeroCheckAndValveClosure(LabKind kind)
        {
            var s = new LabSession(LabDefinition.Get(kind));
            s.SetConnections(true, true, true, true, true); s.Cancel();
            Assert.AreEqual(LabConnectionAction.None, LabConnectionStage.Action(s, false));
            Assert.AreEqual(LabConnectionAction.None, LabConnectionStage.Action(s, true));
            Assert.IsTrue(s.CheckFinalZero(0, 0, 0, true));
            Assert.AreEqual(LabConnectionAction.None, LabConnectionStage.Action(s, true));
            s.SetConnections(true, true, true, true, false);
            Assert.AreEqual(LabConnectionAction.Disconnect, LabConnectionStage.Action(s, true));
            Assert.IsTrue(LabConnectionStage.IsRelevant(s, s.Definition.Mechanical ? LabPortKind.Reference : LabPortKind.Sensor, null, true));
            Assert.IsFalse(LabConnectionStage.IsRelevant(s, LabPortKind.Pump, null, true));
            s.SetConnections(true, true, false, true, false);
            Assert.IsTrue(LabConnectionStage.IsRelevant(s, LabPortKind.Interface, null, true));
            s.SetConnections(true, false, false, true, false);
            Assert.IsTrue(LabConnectionStage.IsRelevant(s, LabPortKind.Pump, null, true));
        }

        [Test]
        public void AssessmentKeepsAssemblyChoicesWithoutGivingTheCorrectPair()
        {
            var s = new LabSession(LabDefinition.Get(LabKind.Pressure76));
            s.SetMode(LabMode.Assessment);
            Assert.IsTrue(LabConnectionStage.IsRelevant(s, LabPortKind.Current, LabPortKind.Pump, true));
            s.SetConnections(true, true, true, true, true); s.Cancel(); s.CheckFinalZero(0, 0, 0, true);
            s.SetConnections(false, false, false, true, false); s.SetStudentInfo("Студент", "Группа", "");
            Assert.IsTrue(s.FinishShutdown(0, 0, false));
            Assert.AreEqual(LabConnectionAction.None, LabConnectionStage.Action(s, true));
        }
    }
}
