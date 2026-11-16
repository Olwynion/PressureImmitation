namespace Laboratory.Tests
{
    using System.Linq;
    using System.Reflection;
    using IKCSU260.Menu;
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestLaboratoryRevision
    {
        [TestCase(true)]
        [TestCase(false)]
        public void PassiveBleedIsSeparatedFromWrongManualRegulation(bool passive)
        {
            var s = new LabSession(LabDefinition.Get(LabKind.Pressure76));
            var d = s.Definition;
            s.SetConnections(true, true, true, true, true);
            Assert.IsTrue(s.Prepare()); s.Observe(d.TrialPressure, 1); s.Observe(0, 1);
            Assert.IsTrue(s.Begin()); Assert.IsTrue(s.Record(0, 0));
            s.Observe(d.Target(1) - d.TargetTolerance * 4, 1);
            float change = -d.DirectionTolerance * 2;
            s.Observe(d.Target(1) - d.TargetTolerance * 4 + change, 1, passive ? change : 0f);
            Assert.AreEqual(passive, s.Record(d.Target(1), d.Target(1)));
        }

        [Test]
        public void IsolationClearsHoverSelectionAndPreventsReactivation()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var outlineField = typeof(ValveController).GetField("outline", BindingFlags.Instance | BindingFlags.NonPublic);
                var outline = (Behaviour)go.AddComponent(outlineField.FieldType);
                var valve = go.AddComponent<ValveController>();
                outlineField.SetValue(valve, outline);
                valve.ConfigureLaboratoryBranch(go.transform);
                valve.OnHoverEnter(); valve.SetSelected(true);
                Assert.IsTrue(outline.enabled);
                valve.SetLaboratoryIsolation(true);
                Assert.IsFalse(outline.enabled); Assert.IsFalse(valve.IsSelected);
                Assert.IsTrue(valve.IsFullyClosed());
                valve.OnHoverEnter(); valve.SetSelected(true);
                Assert.IsFalse(outline.enabled);
                valve.SetLaboratoryIsolation(false);
                Assert.IsFalse(outline.enabled);
                valve.OnHoverEnter(); Assert.IsTrue(outline.enabled);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void PressureSetupFollowsManualAndHasOnlySupportedOptions(LabKind kind)
        {
            var go = new GameObject();
            try
            {
                var menu = go.AddComponent<MenuSystem>(); menu.Initialize(); menu.SelectLaboratory(kind, false);
                CollectionAssert.AreEqual(new[] { "Измерение", "Эмуляция", "Симуляция", "Поверка ПД", "Архив", "Настройки" },
                    menu.CurrentNode.GetChildren().Select(n => n.displayName));
                menu.CurrentNode.selectedChild = menu.CurrentNode.GetChildren().First(n => n.id == "calibration");
                menu.SelectCurrentItem();
                CollectionAssert.AreEqual(new[] { "Электронный ПД", "Механический ПД" }, menu.CurrentNode.GetChildren().Select(n => n.id));
                menu.CurrentNode.selectedChild = menu.CurrentNode.GetChildren().First(n => n.id == (kind == LabKind.Manometer75 ? "Механический ПД" : "Электронный ПД"));
                menu.SelectCurrentItem();
                Assert.AreEqual("Эталонный датчик", menu.CurrentNode.id);
                CollectionAssert.AreEqual(new[] { "кПа", "МПа" }, menu.CurrentNode.GetChildren().Select(n => n.id));
                menu.CurrentNode.selectedChild = menu.CurrentNode.GetChildren().First(n => n.id == menu.Laboratory.Definition.ReferenceUnit);
                menu.SelectCurrentItem();
                if (kind == LabKind.Manometer75)
                {
                    Assert.IsTrue(menu.PressureVerificationConfigured);
                    Assert.IsTrue(menu.LaboratorySettingsMatch());
                }
                else
                {
                    Assert.AreEqual("Единицы поверяемого", menu.CurrentNode.id);
                    menu.SelectCurrentItem();
                    Assert.AreEqual("Выходной сигнал", menu.CurrentNode.id);
                    CollectionAssert.AreEqual(new[] { "0-5 мА", "4-20 мА" }, menu.CurrentNode.GetChildren().Select(n => n.id));
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(LabKind.Manometer75)]
        [TestCase(LabKind.Pressure76)]
        [TestCase(LabKind.Vacuum77)]
        public void GuideChangesWithSetupAndTrappedPressureButAssessmentHidesAnswers(LabKind kind)
        {
            var s = new LabSession(LabDefinition.Get(kind));
            var data = new MenuSystem.CalibrationData();
            StringAssert.Contains("пневматический", LabGuidance.Live(s, data, false, 0, 0, false));
            s.SetConnections(true, false, false, true, false);
            StringAssert.Contains("цифровой", LabGuidance.Live(s, data, false, 0, 0, false));
            s.Cancel();
            StringAssert.Contains("заперто", LabGuidance.Live(s, data, false, 0, .1f, false));
            StringAssert.Contains("восстановите", LabGuidance.Live(s, data, true, 0, 0, false));
            var assessment = new LabSession(s.Definition); assessment.SetMode(LabMode.Assessment);
            StringAssert.DoesNotContain("4-20", LabGuidance.Live(assessment, data, true, 0, 0, false));
            StringAssert.DoesNotContain("Механический ПД", LabGuidance.Live(assessment, data, true, 0, 0, false));
        }
    }
}
