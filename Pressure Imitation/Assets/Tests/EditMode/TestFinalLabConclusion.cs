namespace Laboratory.Tests
{
    using System;
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestFinalLabConclusion
    {
        private static LabSession Measured(LabKind kind, LabFault fault, LabMode mode)
        {
            var d = LabDefinition.Get(kind); var s = new LabSession(d);
            s.SetMode(mode); s.SetFault(fault); s.SetConnections(true, true, true, true, true);
            Assert.IsTrue(s.Prepare()); s.Observe(d.TrialPressure, 1); s.Observe(0, 1);
            s.ConfirmIksuConfiguration("Проверено"); Assert.IsTrue(s.Begin());
            for (int i = 0; i < d.PointCount; i++) { s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, LabFaultModel.Reading(d, fault, s.Target, false))); }
            s.Observe(d.HoldPressure, 300);
            for (int i = 0; i < d.PointCount; i++) { s.Observe(s.Target, 1); Assert.IsTrue(s.Record(s.Target, LabFaultModel.Reading(d, fault, s.Target, true))); }
            s.SetStudentInfo("Тест", "Группа", ""); return s;
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void FinalResultRequiresZeroAndShutdownForEveryModeAndFault(LabKind kind)
        {
            foreach (LabMode mode in Enum.GetValues(typeof(LabMode)))
            foreach (LabFault fault in Enum.GetValues(typeof(LabFault)))
            {
                var s = Measured(kind, fault, mode);
                Assert.IsFalse(s.FinalConclusionReady); StringAssert.StartsWith("ПРЕДВАРИТЕЛЬНО", s.Verdict);
                StringAssert.DoesNotContain("ГОДЕН", s.Verdict);
                StringAssert.Contains("Проверка нуля не выполнена", s.VerdictExplanation);
                StringAssert.Contains("Предварительное заключение", LabProtocolPrint.Render(s));
                Assert.IsFalse(s.FinishShutdown(0, 0, false));
                Assert.IsTrue(s.CheckFinalZero(0, 0, LabFaultModel.Reading(s.Definition, fault, 0, true), true));
                Assert.IsFalse(s.FinalConclusionReady); StringAssert.DoesNotContain("ГОДЕН", s.Verdict);
                s.SetConnections(false, false, false, true, false); Assert.IsTrue(s.FinishShutdown(0, 0, false));
                Assert.IsTrue(s.FinalConclusionReady);
                Assert.AreEqual(fault == LabFault.Healthy ? "ГОДЕН" : "НЕ ГОДЕН", s.Verdict);
                StringAssert.Contains("γmax", s.VerdictExplanation); StringAssert.Contains("βприв max", s.VerdictExplanation);
                StringAssert.Contains("Ноль:", s.VerdictExplanation); StringAssert.Contains("допуск", s.VerdictExplanation);
                StringAssert.Contains("Итоговое учебное заключение", LabProtocolPrint.Render(s));
                StringAssert.Contains("Обоснование заключения;", s.ExportCsv());
                Assert.AreEqual(s.Verdict, LabSession.Restore(s.Capture()).Verdict);
            }
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void ZeroFailureOverridesPassingCycleAndInvalidatedZeroRemainsPreliminary(LabKind kind)
        {
            var s = Measured(kind, LabFault.Healthy, LabMode.Learning);
            Assert.IsTrue(s.MeasuredCharacteristicsWithinTolerance);
            Assert.IsTrue(s.CheckFinalZero(0, 0, s.Definition.Span * s.Definition.Accuracy / 50f, true));
            StringAssert.Contains("ПРЕВЫШЕНИЕ", s.VerdictExplanation); Assert.IsFalse(s.FinalConclusionReady);
            s.ObserveShutdownPressure(.01f, .01f);
            Assert.IsFalse(s.ZeroChecked); Assert.IsFalse(s.FinalConclusionReady);
            Assert.IsTrue(s.CheckFinalZero(0, 0, s.Definition.Span * s.Definition.Accuracy / 50f, true));
            s.SetConnections(false, false, false, true, false); Assert.IsTrue(s.FinishShutdown(0, 0, false));
            Assert.AreEqual("НЕ ГОДЕН", s.Verdict);
            var saved = JsonUtility.FromJson<LabSessionSnapshot>(JsonUtility.ToJson(s.Capture())); saved.ZeroChecked = false;
            var restored = LabSession.Restore(saved);
            Assert.IsFalse(restored.FinalConclusionReady); StringAssert.DoesNotContain("ГОДЕН", restored.Verdict);
        }
    }
}
