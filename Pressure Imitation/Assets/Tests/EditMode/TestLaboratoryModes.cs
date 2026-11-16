using System;
using System.Linq;
using IKCSU260.Menu;
using Laboratory;
using NUnit.Framework;
using UnityEngine;

public class TestLaboratoryModes
{
    [TestCase(LabKind.Manometer75, LabMode.Learning)]
    [TestCase(LabKind.Pressure76, LabMode.Learning)]
    [TestCase(LabKind.Vacuum77, LabMode.Learning)]
    [TestCase(LabKind.Manometer75, LabMode.Assessment)]
    [TestCase(LabKind.Pressure76, LabMode.Assessment)]
    [TestCase(LabKind.Vacuum77, LabMode.Assessment)]
    public void ManualSetup_IsRequiredAndChangesDuringMeasurementAreRejected(LabKind kind, LabMode mode)
    {
        var root = new GameObject();
        try
        {
            root.AddComponent<IKCSU260.MainController.MainController>();
            var menu = root.AddComponent<MenuSystem>(); menu.Initialize(); menu.SelectLaboratory(kind, false);
            var s = menu.Laboratory; var d = s.Definition; s.SetMode(mode);
            Assert.IsFalse(menu.LaboratorySettingsMatch());
            s.SetConnections(true, true, true, true, true); s.Prepare(); s.Observe(d.TrialPressure, 1); s.Observe(0, 1);
            menu.StartCalibrationProcess(); Assert.IsFalse(menu.GetCalibrationData().isCalibrationActive);
            var calibration = menu.CurrentNode.GetChildren().First(n => n.id == "calibration");
            Choose(calibration, "Тип датчика", d.Mechanical ? "Механический ПД" : "Электронный ПД");
            Choose(calibration, "Эталонный датчик", d.ReferenceUnit);
            Choose(calibration, "Единицы поверяемого", d.Unit);
            Choose(calibration, "Выходной сигнал", "4-20 мА");
            var data = menu.GetCalibrationData(); data.lowerLimit = d.Lower; data.upperLimit = d.Upper;
            Assert.IsTrue(menu.LaboratorySettingsMatch()); menu.StartCalibrationProcess(); Assert.IsTrue(data.isCalibrationActive);
            StringAssert.Contains(d.ReferenceUnit, s.IksuConfiguration);
            data.upperLimit += 1;
            menu.SetCalibrationValue(s.Target, s.Target); Assert.IsFalse(menu.LastSampleAccepted);
            Assert.IsFalse(s.Rows[0].ForwardDone);
            data.upperLimit = d.Upper; s.Observe(s.Target, 1); menu.SetCalibrationValue(s.Target, s.Target);
            Assert.IsTrue(menu.LastSampleAccepted);
            Assert.AreEqual(mode == LabMode.Assessment ? 2 : 0, s.RejectedActions);
            StringAssert.Contains("Режим;" + LabGuidance.ModeTitle(mode), s.ExportCsv());
            Assert.IsFalse(s.SetMode(mode == LabMode.Learning ? LabMode.Assessment : LabMode.Learning));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static void Choose(MenuSystem.MenuNode root, string group, string item)
    {
        root.GetChildren().First(n => n.id == group).GetChildren().First(n => n.id == item).onSelect();
    }

    [TestCase(LabKind.Manometer75)]
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void LearningHintsFollowAssemblyButAssessmentDoesNotRevealConfiguration(LabKind kind)
    {
        var s = new LabSession(LabDefinition.Get(kind));
        StringAssert.Contains("пневматический выход", LabGuidance.Next(s, false, false));
        s.SetConnections(true, false, false, true, false);
        StringAssert.Contains("цифровой выход", LabGuidance.Next(s, false, false));
        Assert.IsTrue(s.SetMode(LabMode.Assessment));
        string assessment = LabGuidance.Next(s, false, false);
        StringAssert.DoesNotContain("Механический ПД", assessment);
        StringAssert.DoesNotContain("Электронный ПД", assessment);
        StringAssert.DoesNotContain("4–20", assessment);
        StringAssert.DoesNotContain("эталон —", assessment);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetMode((LabMode)99));
    }
}
