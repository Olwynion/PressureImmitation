using System;
using IKCSU260.Menu;
using Laboratory;
using NUnit.Framework;
using UnityEngine;

public class TestLaboratoryScenarios
{
    [Test]
    public void Ports_AcceptOnlyMatchingPressureDigitalAndCurrentPairs()
    {
        foreach (LabPortKind first in Enum.GetValues(typeof(LabPortKind)))
        foreach (LabPortKind second in Enum.GetValues(typeof(LabPortKind)))
        {
            bool expected = (first == LabPortKind.Pump && second == LabPortKind.Collector) ||
                (first == LabPortKind.Collector && second == LabPortKind.Pump) ||
                (first == LabPortKind.Reference && second == LabPortKind.Interface) ||
                (first == LabPortKind.Interface && second == LabPortKind.Reference) ||
                (first == LabPortKind.Sensor && second == LabPortKind.Current) ||
                (first == LabPortKind.Current && second == LabPortKind.Sensor);
            Assert.AreEqual(expected, LabConnectionPorts.Compatible(first, second), first + " → " + second);
        }
    }

    [Test]
    public void InstantPortAction_DoesNotRemainInInteractionStack()
    {
        var root = new GameObject();
        try
        {
            var interaction = root.AddComponent<InteractionSystem>();
            var port = root.AddComponent<LabConnectionPort>();
            interaction.StartCurrentAction(port);
            Assert.IsFalse(interaction.IsActionActive());
            Assert.IsFalse(interaction.IsMovementBlocked());
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void HoldingIksu_RefreshesCollidersAndKeepsPortsAccessible()
    {
        var root = new GameObject();
        var previousLock = Cursor.lockState; bool previousVisible = Cursor.visible;
        try
        {
            var instrument = root.AddComponent<IKSU_260>();
            var body = root.AddComponent<BoxCollider>();
            var removed = root.AddComponent<CapsuleCollider>();
            typeof(IKSU_260).GetField("_allColliders", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(instrument, new Collider[] { body, removed });
            UnityEngine.Object.DestroyImmediate(removed);
            var portObject = new GameObject("Late-created port"); portObject.transform.SetParent(root.transform);
            portObject.AddComponent<LabConnectionPort>(); var portCollider = portObject.AddComponent<SphereCollider>();
            var disabled = root.AddComponent<SphereCollider>(); disabled.enabled = false;
            Assert.DoesNotThrow(() => instrument.Interact(null));
            Assert.IsTrue(instrument.IsActive); Assert.IsFalse(body.enabled); Assert.IsTrue(portCollider.enabled);
            Assert.DoesNotThrow(() => instrument.StopInteraction());
            Assert.IsTrue(body.enabled); Assert.IsFalse(disabled.enabled); Assert.IsTrue(portCollider.enabled);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
        }
    }

    private LabSession Ready(LabKind kind)
    {
        var s = new LabSession(LabDefinition.Get(kind));
        s.SetConnections(true, true, !s.Definition.Mechanical, true, true);
        Assert.IsTrue(s.Prepare());
        s.Observe(s.Definition.TrialPressure, 1);
        s.Observe(0, 1);
        Assert.AreEqual(LabPhase.Ready, s.Phase);
        Assert.IsTrue(s.Begin());
        return s;
    }

    private void Forward(LabSession s, float error = 0)
    {
        for (int i = 0; i < s.Rows.Count; i++)
        {
            float target = s.Definition.Target(i);
            s.Observe(target, 1);
            Assert.IsTrue(s.Record(target, target + error), s.Message);
        }
        Assert.AreEqual(LabPhase.Hold, s.Phase);
    }

    private void Backward(LabSession s, float error = 0)
    {
        for (int i = s.Rows.Count - 1; i >= 0; i--)
        {
            float target = s.Definition.Target(i);
            s.Observe(target, 1);
            Assert.IsTrue(s.Record(target, target + error), s.Message);
        }
        Assert.IsTrue(s.Complete);
    }

    [TestCase(LabKind.Manometer75, 9, 0, 4, 6, 1.5f)]
    [TestCase(LabKind.Pressure76, 7, 0, 6, 6, 0.8f)]
    [TestCase(LabKind.Vacuum77, 6, -85, 150, 150, 0.5f)]
    public void TextbookPoints_AreIndependentOfRatedRange(LabKind kind, int count, float first, float last, float upper, float accuracy)
    {
        var d = LabDefinition.Get(kind);
        Assert.AreEqual(count, d.PointCount); Assert.AreEqual(first, d.Target(0));
        Assert.AreEqual(last, d.Target(count - 1)); Assert.AreEqual(upper, d.Upper);
        Assert.AreEqual(accuracy, d.Accuracy);
    }

    [TestCase(-100, 4)] [TestCase(-85, 4.96f)] [TestCase(0, 10.4f)] [TestCase(150, 20)]
    public void VacuumCurrent_UsesRated250KpaSpan(float pressure, float current)
    {
        Assert.AreEqual(current, LabDefinition.CurrentFromPressure(pressure, -100, 150, "4-20 мА"), 0.00001f);
        Assert.AreEqual(pressure, LabDefinition.PressureFromCurrent(current, -100, 150, "4-20 мА"), 0.0001f);
    }

    [TestCase("0-5 мА", 2.5f)] [TestCase("0-20 мА", 10)] [TestCase("4-20 мА", 12)]
    public void CurrentRanges_UseTheirOwnEndpoints(string signal, float midpoint)
    {
        Assert.AreEqual(midpoint, LabDefinition.CurrentFromPressure(3, 0, 6, signal));
    }

    [Test]
    public void Units_RoundTripNegativePressure()
    {
        Assert.AreEqual(-0.085f, LabDefinition.Convert(-85, "кПа", "МПа"), 0.000001f);
        Assert.AreEqual(-85, LabDefinition.Convert(LabDefinition.Convert(-85, "кПа", "кгс/см²"), "кгс/см²", "кПа"), 0.0001f);
    }

    [Test]
    public void Preparation_RejectsMissingOrReversedCurrentLoop()
    {
        var s = new LabSession(LabDefinition.Get(LabKind.Pressure76));
        Assert.IsFalse(s.Prepare());
        s.SetConnections(true, true, true, false, true); Assert.IsFalse(s.Prepare());
        s.SetConnections(true, true, true, true, true); Assert.IsTrue(s.Prepare());
        Assert.IsFalse(s.Begin());
        s.Observe(1, 1); Assert.AreEqual(LabPhase.TrialZero, s.Phase);
        Assert.IsFalse(s.Begin()); s.Observe(0, 1); Assert.IsTrue(s.Begin());
    }

    [Test]
    public void MechanicalPreparation_DoesNotRequireCurrentLoop()
    {
        Assert.AreEqual(LabPhase.Forward, Ready(LabKind.Manometer75).Phase);
    }

    [TestCase(LabKind.Manometer75)] [TestCase(LabKind.Pressure76)] [TestCase(LabKind.Vacuum77)]
    public void FullProcedure_RequiresHoldAndBothPasses(LabKind kind)
    {
        var s = Ready(kind);
        Assert.AreEqual("НЕ ЗАВЕРШЕНО", s.Verdict);
        Forward(s);
        Assert.IsFalse(s.Record(s.Target, s.Target));
        s.Observe(s.Definition.HoldPressure, 299);
        Assert.AreEqual(LabPhase.Hold, s.Phase);
        s.Observe(s.Definition.HoldPressure, 1);
        Backward(s);
        Assert.IsFalse(s.FinalConclusionReady); StringAssert.StartsWith("ПРЕДВАРИТЕЛЬНО", s.Verdict); Assert.IsTrue(s.MeasuredCharacteristicsWithinTolerance);
    }

    [Test]
    public void MechanicalHold_UsesSixEvenThoughLastPointIsFour()
    {
        var s = Ready(LabKind.Manometer75); Forward(s);
        s.Observe(4, 600); Assert.AreEqual(0, s.HoldElapsed);
        s.Observe(6, 250); s.Observe(5.9f, 10); Assert.AreEqual(0, s.HoldElapsed);
        s.Observe(6, 300); Assert.AreEqual(LabPhase.Backward, s.Phase);
    }

    [Test]
    public void Record_RejectsWrongTargetNonFiniteAndDirectionReversal()
    {
        var s = Ready(LabKind.Pressure76);
        Assert.IsFalse(s.Record(0, float.NaN));
        Assert.IsTrue(s.Record(0, 0)); Assert.IsFalse(s.Record(.5f, .5f));
        s.Observe(.7f, 1); s.Observe(.5f, 1); s.Observe(1, 1);
        Assert.IsFalse(s.Record(1, 1)); Assert.IsFalse(s.Rows[1].ForwardDone);
    }

    [Test]
    public void Disconnection_InvalidatesCycleAndRequiresNewTrial()
    {
        var s = Ready(LabKind.Pressure76); Assert.IsTrue(s.Record(0, 0));
        s.SetConnections(true, false, true, true, true);
        Assert.AreEqual(LabPhase.Preparation, s.Phase); Assert.IsFalse(s.Rows[0].ForwardDone);
        s.SetConnections(true, true, true, true, true); Assert.IsFalse(s.Begin());
    }

    [Test]
    public void Variation_CanFailEvenWhenEachErrorIsWithinClass()
    {
        var s = Ready(LabKind.Pressure76);
        Forward(s, s.Definition.Span * 0.006f);
        s.Observe(s.Definition.HoldPressure, 300);
        Backward(s, -s.Definition.Span * 0.006f);
        Assert.Less(s.MaximumGamma, s.Definition.Accuracy);
        Assert.Greater(s.MaximumVariation, s.Definition.Accuracy);
        Assert.IsFalse(s.FinalConclusionReady); StringAssert.StartsWith("ПРЕДВАРИТЕЛЬНО", s.Verdict); Assert.IsFalse(s.MeasuredCharacteristicsWithinTolerance);
    }

    [Test]
    public void Export_IncompleteRowsAreBlankAndNeverPassed()
    {
        var s = Ready(LabKind.Vacuum77); s.Cancel();
        string csv = s.ExportCsv();
        StringAssert.Contains("Заключение;НЕ ЗАВЕРШЕНО", csv);
        StringAssert.Contains("НПИ;-100", csv); StringAssert.Contains("-85;;;;;;;;;;", csv);
        StringAssert.DoesNotContain("Заключение;ГОДЕН", csv);
    }

    [Test]
    public void AcceleratedTime_IsExplicitAndCannotChangeDuringMeasurements()
    {
        var s = new LabSession(LabDefinition.Get(LabKind.Pressure76)); Assert.IsTrue(s.SetTimeScale(10));
        s.SetConnections(true, true, true, true, true); s.Prepare(); s.Observe(1, 1); s.Observe(0, 1); s.Begin();
        Assert.IsFalse(s.SetTimeScale(1)); Forward(s); s.Observe(6, 30);
        Assert.AreEqual(LabPhase.Backward, s.Phase); StringAssert.Contains("Время учебное;×10", s.ExportCsv());
    }

    [Test]
    public void Menu_UsesSelectedScenarioAndGuardsConfiguration()
    {
        var go = new GameObject();
        try
        {
            var menu = go.AddComponent<MenuSystem>(); menu.Initialize(); menu.SelectLaboratory(LabKind.Vacuum77);
            menu.StartCalibrationProcess(); Assert.IsFalse(menu.GetCalibrationData().isCalibrationActive);
            var session = menu.Laboratory; session.SetConnections(true, true, true, true, true);
            session.Prepare(); session.Observe(50, 1); session.Observe(0, 1);
            menu.GetCalibrationData().lowerLimit = 0; menu.StartCalibrationProcess(); Assert.IsFalse(menu.GetCalibrationData().isCalibrationActive);
            menu.GetCalibrationData().lowerLimit = -100; menu.StartCalibrationProcess();
            Assert.AreEqual(6, menu.GetCalibrationData().calibrationPoints.Count);
            Assert.AreEqual(-85, menu.GetCalibrationData().calibrationPoints[0].targetPressure);
            menu.SetCalibrationValue(-85, -84.8f); Assert.IsTrue(menu.LastSampleAccepted);
            Assert.AreEqual(1, menu.GetCalibrationData().currentCalibrationStep);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void PhysicalPump_VacuumStopsAtMinus88AndVentingReturnsToZero()
    {
        var go = new GameObject();
        try
        {
            var pressure = go.AddComponent<PressureController>(); pressure.ConfigureLaboratory(true);
            pressure.SetVacuumMode(true); Assert.IsTrue(pressure.VacuumMode);
            pressure.AdjustPressureMpa(-1); Assert.AreEqual(-0.088f, pressure.GetPressureInMPa(), 0.000001f);
            pressure.VentTowardsZero(1); Assert.AreEqual(0, pressure.GetPressureInMPa());
            pressure.ConfigureLaboratory(false); pressure.SetVacuumMode(true); Assert.IsFalse(pressure.VacuumMode);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void ReconnectingTube_RecreatesTriangleMesh()
    {
        var go = new GameObject();
        try
        {
            var line = go.AddComponent<LineRenderer>(); line.positionCount = 2;
            line.SetPositions(new[] { Vector3.zero, Vector3.right });
            var visual = go.AddComponent<ThreeD.ConnectionTubeVisual>();
            int triangles = go.GetComponent<MeshFilter>().sharedMesh.triangles.Length;
            Assert.Greater(triangles, 0);
            visual.enabled = false; visual.enabled = true;
            Assert.AreEqual(triangles, go.GetComponent<MeshFilter>().sharedMesh.triangles.Length);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void RecordingSample_IsFreshAndPairsReferenceWithSensor()
    {
        var go = new GameObject();
        try
        {
            var pressure = go.AddComponent<PressureController>();
            var measurement = go.AddComponent<PressureMeasurement>(); measurement.Initialize();
            var menu = go.AddComponent<MenuSystem>(); menu.Initialize();
            var sensor = go.AddComponent<TestSensorEmulator>(); sensor.SetCalibrationErrors(1, 0); sensor.SetNoiseEnabled(false);
            var bridge = go.AddComponent<Pressure.PressureDataBridge>(); bridge.SetPressureController(pressure); bridge.BindLaboratory(null, menu);
            typeof(Pressure.PressureDataBridge).GetField("testSensorEmulator", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(bridge, sensor);
            pressure.SetPressureDirectly(1); bridge.SampleImmediately(); float first = bridge.ReferencePressure;
            pressure.SetPressureDirectly(2); bridge.SampleImmediately();
            Assert.IsTrue(bridge.HasSample); Assert.Greater(bridge.ReferencePressure, first);
            Assert.AreEqual(bridge.ReferencePressure, bridge.SensorPressure, 0.000001f);
            Assert.AreEqual(0.2f, bridge.CurrentPressureMPa, 0.000001f);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [TestCase(LabKind.Manometer75, 0)]
    [TestCase(LabKind.Pressure76, 3)]
    [TestCase(LabKind.Vacuum77, 2)]
    public void Isolation_ClosesEveryOtherPhysicalValve(LabKind kind, int selected)
    {
        var root = new GameObject();
        try
        {
            var valves = new ValveController[5];
            for (int i = 0; i < valves.Length; i++)
            {
                var go = new GameObject("Branch " + i); go.transform.SetParent(root.transform);
                valves[i] = go.AddComponent<ValveController>(); valves[i].ConfigureLaboratoryBranch(go.transform);
                valves[i].SetClosureDegree(0);
            }
            var bank = root.AddComponent<LabValveBank>(); bank.Initialize(valves);
            Assert.AreEqual(selected, LabValveBank.BranchFor(kind)); bank.SelectBranch(selected);
            for (int i = 0; i < valves.Length; i++)
            {
                Assert.AreEqual(i != selected, valves[i].IsLaboratoryLocked);
                Assert.AreEqual(i != selected, valves[i].IsFullyClosed());
                if (i != selected) { valves[i].SetClosureDegree(0); Assert.IsTrue(valves[i].IsFullyClosed()); }
            }
            bank.SetSelectedOpen(false); Assert.IsFalse(bank.SelectedOpen);
            bank.SetSelectedOpen(true); Assert.IsTrue(bank.SelectedOpen);
            bank.SelectBranch((selected + 1) % 5); Assert.IsTrue(valves[selected].IsFullyClosed());
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void ClosedBranch_PreservesTrappedPressure()
    {
        var root = new GameObject();
        try
        {
            var valve = root.AddComponent<ValveController>(); valve.ConfigureLaboratoryBranch(root.transform);
            var bank = root.AddComponent<LabValveBank>(); bank.Initialize(new[] { valve }); bank.SelectBranch(0);
            bank.SetSelectedOpen(true); bank.Observe(0.3f);
            bank.SetSelectedOpen(false); bank.Observe(0);
            Assert.AreEqual(0.3f, bank.SelectedPressure);
            bank.SetSelectedOpen(true); bank.Observe(0.1f);
            Assert.AreEqual(0.1f, bank.SelectedPressure);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void IsolatedSensor_KeepsBackwardReadingWhenProcedureResets(LabKind kind)
    {
        var root = new GameObject();
        try
        {
            var menu = root.AddComponent<MenuSystem>(); menu.Initialize(); menu.SelectLaboratory(kind);
            var session = menu.Laboratory;
            session.SetConnections(true, true, true, true, true);
            session.Prepare(); session.Observe(session.Definition.TrialPressure, 1); session.Observe(0, 1); session.Begin();
            Forward(session); session.Observe(session.Definition.HoldPressure, 300);
            Assert.IsTrue(session.IsBackward);
            var valve = root.AddComponent<ValveController>(); valve.ConfigureLaboratoryBranch(root.transform);
            var bank = root.AddComponent<LabValveBank>(); bank.Initialize(new[] { valve }); bank.SelectBranch(0); bank.SetSelectedOpen(true);
            var workbench = root.AddComponent<LabWorkbench>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(LabWorkbench).GetField("_menu", flags).SetValue(workbench, menu);
            typeof(LabWorkbench).GetField("_pneumatic", flags).SetValue(workbench, true);
            typeof(LabWorkbench).GetProperty("Valves").SetValue(workbench, bank);
            float pressure = kind == LabKind.Vacuum77 ? -0.05f : 0.2f;
            float before = workbench.SensorReadingMpa(pressure);
            bank.SetSelectedOpen(false);
            session.SetConnections(true, true, true, true, false);
            Assert.AreEqual(LabPhase.Preparation, session.Phase);
            Assert.AreEqual(before, workbench.SensorReadingMpa(0), 0.0000001f);
            Assert.AreEqual(before, workbench.SensorReadingMpa(0.4f), 0.0000001f);
            bank.SetSelectedOpen(true);
            Assert.AreNotEqual(before, workbench.SensorReadingMpa(0.4f));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
}
