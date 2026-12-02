using System;
using Laboratory;
using NUnit.Framework;
using IKCSU260.Menu;
using UnityEngine;

public class TestLaboratoryFaults
{
    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void CompletingCycleAndClosingValve_DoNotResetFaultHysteresis(LabKind kind)
    {
        foreach (LabFault fault in Enum.GetValues(typeof(LabFault)))
        {
            var root = new GameObject();
            try
            {
                var menu = root.AddComponent<MenuSystem>(); menu.Initialize(); menu.SelectLaboratory(kind);
                var s = menu.Laboratory; var d = s.Definition; s.SetFault(fault);
                var valve = root.AddComponent<ValveController>(); valve.ConfigureLaboratoryBranch(root.transform);
                var bank = root.AddComponent<LabValveBank>(); bank.Initialize(new[] { valve }); bank.SelectBranch(0); bank.SetSelectedOpen(true);
                var wb = root.AddComponent<LabWorkbench>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(LabWorkbench).GetField("_menu", flags).SetValue(wb, menu);
                typeof(LabWorkbench).GetField("_pneumatic", flags).SetValue(wb, true);
                typeof(LabWorkbench).GetProperty("Valves").SetValue(wb, bank);
                s.SetConnections(true, true, true, true, true); s.Prepare(); s.Observe(d.TrialPressure, 1); s.Observe(0, 1); s.Begin();
                float last = 0, pressure = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < d.PointCount; i++)
                    {
                        float target = s.Target; s.Observe(target, 1);
                        pressure = LabDefinition.Convert(target, d.Unit, "МПа");
                        last = wb.SensorReadingMpa(pressure);
                        Assert.IsTrue(s.Record(target, LabDefinition.Convert(last, "МПа", d.Unit)), s.Message);
                    }
                    if (pass == 0) s.Observe(d.HoldPressure, 300);
                }
                Assert.IsTrue(s.Complete);
                Assert.AreEqual(last, wb.SensorReadingMpa(pressure), 0.0000001f, "Показание после завершения");
                bank.SetSelectedOpen(false); s.SetConnections(true, true, true, true, false);
                Assert.AreEqual(last, wb.SensorReadingMpa(0.4f), 0.0000001f, "Показание в закрытой ветви");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void FullCycles_DistinguishAllFaultsAndExportTheirIdentity(LabKind kind)
    {
        foreach (LabFault fault in Enum.GetValues(typeof(LabFault)))
        {
            var d = LabDefinition.Get(kind);
            var session = new LabSession(d);
            Assert.IsTrue(session.SetFault(fault));
            session.SetConnections(true, true, true, true, true);
            Assert.IsTrue(session.Prepare()); session.Observe(d.TrialPressure, 1); session.Observe(0, 1);
            Assert.IsTrue(session.Begin());
            for (int i = 0; i < d.PointCount; i++)
            {
                float target = d.Target(i); session.Observe(target, 1);
                Assert.IsTrue(session.Record(target, LabFaultModel.Reading(d, fault, target, false)), session.Message);
            }
            session.Observe(d.HoldPressure, 300);
            for (int i = d.PointCount - 1; i >= 0; i--)
            {
                float target = d.Target(i); session.Observe(target, 1);
                Assert.IsTrue(session.Record(target, LabFaultModel.Reading(d, fault, target, true)), session.Message);
            }
            Assert.IsTrue(session.Complete);
            Assert.IsFalse(session.FinalConclusionReady);
            StringAssert.StartsWith("ПРЕДВАРИТЕЛЬНО", session.Verdict);
            Assert.AreEqual(fault == LabFault.Healthy, session.MeasuredCharacteristicsWithinTolerance, kind + " " + fault);
            string completed = session.ExportCsv();
            Assert.IsFalse(session.SetFault(fault == LabFault.Healthy ? LabFault.ZeroShift : LabFault.Healthy));
            Assert.AreEqual(completed.Split(new[] { "Журнал действий" }, StringSplitOptions.None)[0],
                session.ExportCsv().Split(new[] { "Журнал действий" }, StringSplitOptions.None)[0],
                "Попытка смены дефекта может попасть в журнал, но не меняет измерения и состояние прибора");
            if (fault == LabFault.HighVariation)
            {
                Assert.LessOrEqual(session.MaximumGamma, d.Accuracy, "Вариация должна выявляться отдельно от погрешности");
                Assert.Greater(session.MaximumVariation, d.Accuracy);
            }
            else if (fault != LabFault.Healthy) Assert.Greater(session.MaximumGamma, d.Accuracy);
            StringAssert.Contains("Учебное состояние;" + LabFaultModel.Title(fault), session.ExportCsv());
        }
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void FaultChoice_IsFrozenAfterTrialStartsAndCannotRewriteCompletedData(LabKind kind)
    {
        var s = new LabSession(LabDefinition.Get(kind));
        Assert.IsTrue(s.SetFault(LabFault.ZeroShift));
        s.SetConnections(true, true, true, true, true); s.Prepare();
        Assert.IsFalse(s.SetFault(LabFault.SpanError)); Assert.AreEqual(LabFault.ZeroShift, s.Fault);
        StringAssert.Contains("НЕ ЗАВЕРШЕНО", s.ExportCsv());
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetFault((LabFault)99));
    }

    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void ZeroShift_IsConstantAndSpanErrorIsProportionalToDistanceFromLowerLimit(LabKind kind)
    {
        var d = LabDefinition.Get(kind);
        foreach (float pressure in new[] { d.Lower, 0f, d.Upper })
        {
            float healthy = LabFaultModel.Reading(d, LabFault.Healthy, pressure, false);
            Assert.AreEqual(d.Span * 2 * d.Accuracy / 100,
                LabFaultModel.Reading(d, LabFault.ZeroShift, pressure, false) - healthy, d.Span * 0.000001f);
            Assert.AreEqual((pressure - d.Lower) * 2 * d.Accuracy / 100,
                LabFaultModel.Reading(d, LabFault.SpanError, pressure, false) - healthy, d.Span * 0.000001f);
        }
    }
}
