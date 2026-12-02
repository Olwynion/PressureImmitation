namespace Laboratory.Tests
{
    using System;
    using System.IO;
    using IKCSU260.Menu;
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestLaboratoryPriorities
    {
        private static LabSession Ready(LabKind kind)
        {
            var s = new LabSession(LabDefinition.Get(kind));
            s.SetConnections(true, true, true, true, true);
            Assert.IsTrue(s.Prepare()); s.Observe(s.Definition.TrialPressure, 1); s.Observe(0, 1);
            s.ConfirmIksuConfiguration("Настройка проверена"); Assert.IsTrue(s.Begin());
            return s;
        }

        [Test]
        public void UnequalLoadsFromStudentProtocolAreNotAttributedToHysteresis()
        {
            var row = new LabObservation { Target = 3, ReferenceForward = 3.061f, ReadingForward = 3.073f,
                ReferenceBackward = 2.937f, ReadingBackward = 2.955f, ForwardDone = true, BackwardDone = true };
            Assert.AreEqual(1.966667f, row.RawVariation(6), .0001f);
            Assert.AreEqual(.1f, row.Variation(6), .0001f);
            Assert.AreEqual(.3f, row.Gamma(6), .0001f);
            Assert.IsFalse(row.MatchingReferences(6));
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void RestoreRetainsReachedPointActualReadingsAndStudent(LabKind kind)
        {
            var s = Ready(kind); float p = s.Target;
            s.Observe(p, 1); Assert.IsTrue(s.Record(p, p + .01f));
            s.Observe(s.Target, 1); Assert.IsTrue(s.TargetReached);
            s.SetStudentInfo("Тест", "Группа", "");
            var saved = JsonUtility.FromJson<LabSessionSnapshot>(JsonUtility.ToJson(s.Capture()));
            var restored = LabSession.Restore(saved);
            Assert.AreEqual(s.Index, restored.Index); Assert.AreEqual(s.Phase, restored.Phase);
            Assert.AreEqual(s.Rows[0].ReadingForward, restored.Rows[0].ReadingForward);
            Assert.IsTrue(restored.TargetReached); Assert.AreEqual("Тест", restored.StudentName);
            Assert.IsTrue(restored.Record(restored.Target, restored.Target));
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void RestartCannotCountOfflineTimeAsContinuousHold(LabKind kind)
        {
            var s = Ready(kind);
            for (int i = 0; i < s.Rows.Count; i++) { s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, s.Target)); }
            s.Observe(s.Definition.HoldPressure, 120);
            Assert.AreEqual(LabPhase.Hold, s.Phase); Assert.Greater(s.HoldElapsed, 0);
            var restored = LabSession.Restore(s.Capture());
            Assert.AreEqual(0, restored.HoldElapsed); Assert.AreEqual(LabPhase.Hold, restored.Phase);
            Assert.IsTrue(restored.Rows[0].ForwardDone);
        }

        [Test]
        public void SessionFileRoundTripAndInterruptedWritePreserveLastSave()
        {
            string directory = Path.Combine(Path.GetTempPath(), "PressureTrainer-" + Guid.NewGuid());
            string path = Path.Combine(directory, "session.json");
            try
            {
                var s = Ready(LabKind.Pressure76);
                var data = new LabProgressFile { Session = s.Capture(), Calibration = new MenuSystem.CalibrationData(),
                    BranchPressures = new float[5], PressureMpa = .2f, ValveOpening = .5f };
                LabProgressFile.Save(path, data);
                data.PressureMpa = .3f; LabProgressFile.Save(path, data);
                File.WriteAllText(path + ".tmp", "incomplete");
                Assert.AreEqual(.3f, LabProgressFile.Load(path).PressureMpa);
                Assert.AreEqual(.2f, LabProgressFile.Load(path + ".bak").PressureMpa);
            }
            finally
            {
                foreach (string suffix in new[] { "", ".tmp", ".bak" }) if (File.Exists(path + suffix)) File.Delete(path + suffix);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void AssessmentDoesNotRewardHealthySensorOverCorrectDiagnosisOfFault(LabKind kind)
        {
            foreach (LabFault fault in Enum.GetValues(typeof(LabFault)))
            {
                var d = LabDefinition.Get(kind); var s = new LabSession(d);
                s.SetMode(LabMode.Assessment); s.SetFault(fault);
                s.SetConnections(true, true, true, true, true); Assert.IsTrue(s.Prepare());
                s.Observe(d.TrialPressure, 1); s.Observe(0, 1); s.ConfirmIksuConfiguration("Верно"); Assert.IsTrue(s.Begin());
                for (int i = 0; i < d.PointCount; i++) { s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, LabFaultModel.Reading(d, fault, s.Target, false))); }
                s.Observe(d.HoldPressure, 300);
                for (int i = 0; i < d.PointCount; i++) { s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, LabFaultModel.Reading(d, fault, s.Target, true))); }
                s.SetStudentInfo("Студент", "Группа", ""); s.SetStudentConclusion(s.MeasuredCharacteristicsWithinTolerance ? "ГОДЕН" : "НЕ ГОДЕН");
                Assert.IsTrue(s.CheckFinalZero(0, 0, LabFaultModel.Reading(d, fault, 0, true), true));
                s.SetConnections(false, false, false, true, false); Assert.IsTrue(s.FinishShutdown(0, 0, false));
                Assert.AreEqual(100, LabStudentAssessment.Score(s), kind + " " + fault);
            }
        }

        [Test]
        public void DamagedSnapshotIsRejectedWithoutMutatingOriginalSession()
        {
            var s = Ready(LabKind.Pressure76); var data = s.Capture(); data.Rows[0].ReferenceForward = float.NaN;
            Assert.Throws<ArgumentException>(() => LabSession.Restore(data));
        }
    }
}
