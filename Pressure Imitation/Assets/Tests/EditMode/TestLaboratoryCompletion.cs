using System;
using Laboratory;
using NUnit.Framework;

public class TestLaboratoryCompletion
{
    private static LabSession Measured(LabKind kind, LabFault fault = LabFault.Healthy, LabMode mode = LabMode.Learning)
    {
        var s = new LabSession(LabDefinition.Get(kind)); var d = s.Definition; s.SetFault(fault); s.SetMode(mode);
        s.SetConnections(true, true, true, true, true); s.Prepare(); s.Observe(d.TrialPressure, 1); s.Observe(0, 1); s.Begin();
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < d.PointCount; i++)
            {
                float target = s.Target; s.Observe(target, 1);
                Assert.IsTrue(s.Record(target, LabFaultModel.Reading(d, fault, target, pass == 1)), s.Message);
            }
            if (pass == 0) s.Observe(d.HoldPressure, 300);
        }
        return s;
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void Shutdown_RequiresBothPressuresZeroExplicitZeroCheckDisconnectPowerAndStudent(LabKind kind)
    {
        var s = Measured(kind);
        Assert.IsTrue(s.Complete); Assert.IsFalse(s.WorkCompleted);
        StringAssert.Contains("ЧЕРНОВИК", LabProtocolPrint.Render(s));
        Assert.IsFalse(s.FinishShutdown(0, 0, false));
        Assert.IsFalse(s.CheckFinalZero(0, 0.2f, 0, true));
        Assert.IsFalse(s.CheckFinalZero(-0.05f, 0, 0, true));
        Assert.IsFalse(s.CheckFinalZero(0, 0, 0, false));
        Assert.IsTrue(s.CheckFinalZero(0, 0, 0, true));
        Assert.IsFalse(s.FinishShutdown(0, 0, true));
        s.SetConnections(false, false, false, true, false);
        Assert.IsFalse(s.FinishShutdown(0, 0, false));
        s.SetStudentInfo("Тестовый Студент", "Т-01", "Преподаватель");
        Assert.IsTrue(s.FinishShutdown(0, 0, false));
        Assert.IsTrue(s.WorkCompleted); Assert.IsTrue(s.FinishedUtc.HasValue);
        StringAssert.DoesNotContain("ЧЕРНОВИК", LabProtocolPrint.Render(s));
        StringAssert.Contains("Выполнение процедуры;ВЫПОЛНЕНО", s.ExportCsv());
        var finished = s.FinishedUtc;
        Assert.IsTrue(s.FinishShutdown(0, 0, false)); Assert.AreEqual(finished, s.FinishedUtc);
        double elapsed = s.Elapsed; s.Observe(0, 600); Assert.AreEqual(elapsed, s.Elapsed);
        s.SetStudentInfo("Изменение", "Другая", "Другой"); Assert.AreEqual("Тестовый Студент", s.StudentName);
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void ZeroShift_IsRecordedAsOutOfToleranceWithoutPreventingSafeShutdown(LabKind kind)
    {
        var s = Measured(kind, LabFault.ZeroShift);
        float reading = LabFaultModel.Reading(s.Definition, s.Fault, 0, true);
        Assert.IsTrue(s.CheckFinalZero(0, 0, reading, true)); Assert.IsFalse(s.ZeroWithinTolerance);
        s.SetConnections(false, false, false, true, false); s.SetStudentInfo("Автотест", "Т-01", "");
        Assert.IsTrue(s.FinishShutdown(0, 0, false)); Assert.AreEqual("НЕ ГОДЕН", s.Verdict);
        StringAssert.Contains("вне допуска", System.Net.WebUtility.HtmlDecode(LabProtocolPrint.Render(s)));
    }

    [Test]
    public void PressureAfterZeroCheck_InvalidatesItAndPreventsStaleConfirmation()
    {
        var s = Measured(LabKind.Vacuum77, LabFault.Healthy, LabMode.Assessment);
        Assert.IsTrue(s.CheckFinalZero(0, 0, 0, true));
        s.ObserveShutdownPressure(0, -0.05f); Assert.IsFalse(s.ZeroChecked); Assert.IsNull(s.ZeroCheckedUtc);
        s.SetStudentInfo("Автотест", "Т-01", ""); s.SetConnections(false, false, false, true, false);
        Assert.IsFalse(s.FinishShutdown(0, 0, false));
        Assert.AreEqual(1, s.RejectedActions);
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void DemoSkip_PreservesRecordedPointsAndRequiresSafeShutdown(LabKind kind)
    {
        var s = new LabSession(LabDefinition.Get(kind));
        s.SetConnections(true, true, true, true, true);
        s.Prepare(); s.Observe(s.Definition.TrialPressure, 1); s.Observe(0, 1); s.Begin();
        float target = s.Target; s.Observe(target, 1);
        Assert.IsTrue(s.Record(target, target));
        var before = s.ExportCsv();
        Assert.IsTrue(LabTestControls.SkipToCompletion(s));
        Assert.IsTrue(s.CanFinish); Assert.IsFalse(s.Complete);
        Assert.IsFalse(s.FinalConclusionReady); Assert.IsFalse(s.ZeroChecked);
        Assert.IsFalse(s.FinishShutdown(.1f, .1f, true));
        Assert.IsFalse(LabTestControls.SkipToCompletion(s));
        StringAssert.Contains("Демонстрационный пропуск", s.CancellationReason);
        var restored = LabSession.Restore(s.Capture());
        Assert.AreEqual(s.ExportCsv(), restored.ExportCsv());
        Assert.IsTrue(restored.CheckFinalZero(0, 0, 0, true));
        restored.SetConnections(false, false, false, true, false);
        restored.SetStudentInfo("Коломеец Андрей", "2-43М", "");
        Assert.IsTrue(restored.FinishShutdown(0, 0, false));
        Assert.IsFalse(restored.FinalConclusionReady);
    }

    [Test]
    public void AbortedRun_CanBeSafelyDisconnectedButRemainsIncompleteInPrint()
    {
        var s = new LabSession(LabDefinition.Get(LabKind.Pressure76));
        s.SetConnections(true, true, true, true, true); s.Prepare(); s.Cancel();
        Assert.IsTrue(s.CheckFinalZero(0, 0, 0, true));
        s.SetConnections(false, false, false, true, false); s.SetStudentInfo("Автотест", "Т-01", "");
        Assert.IsTrue(s.FinishShutdown(0, 0, false)); Assert.IsFalse(s.WorkCompleted);
        StringAssert.Contains("ЧЕРНОВИК", LabProtocolPrint.Render(s));
        StringAssert.Contains("НЕ ЗАВЕРШЕНО", s.ExportCsv());
    }

    [Test]
    public void ZeroReturnOutsideTolerance_FailsInstrumentEvenWhenCycleErrorsPass()
    {
        var s = Measured(LabKind.Pressure76);
        Assert.IsFalse(s.FinalConclusionReady); StringAssert.StartsWith("ПРЕДВАРИТЕЛЬНО", s.Verdict);
        Assert.IsTrue(s.CheckFinalZero(0, 0, s.Definition.Span * s.Definition.Accuracy / 50, true));
        Assert.IsFalse(s.FinalConclusionReady); StringAssert.StartsWith("ПРЕДВАРИТЕЛЬНО", s.Verdict);
        Assert.IsFalse(s.MeasuredCharacteristicsWithinTolerance);
        s.SetStudentInfo("Тест", "Группа", ""); s.SetConnections(false, false, false, true, false);
        Assert.IsTrue(s.FinishShutdown(0, 0, false)); Assert.AreEqual("НЕ ГОДЕН", s.Verdict);
    }

    [Test]
    public void StudentData_IsEncodedInPrintAndQuotedInCsv()
    {
        var s = new LabSession(LabDefinition.Get(LabKind.Pressure76));
        s.SetStudentInfo("<script>alert(1)</script>; \"Имя\"", "=1+1", "А & Б");
        string html = LabProtocolPrint.Render(s);
        StringAssert.DoesNotContain("<script>alert(1)</script>", html);
        StringAssert.Contains("&lt;script&gt;", html); StringAssert.Contains("&amp;", html);
        StringAssert.Contains("А & Б", System.Net.WebUtility.HtmlDecode(html));
        StringAssert.Contains("Группа;\"'=1+1\"", s.ExportCsv());
        Assert.IsFalse(s.CheckFinalZero(float.NaN, 0, 0, true));
    }
}
