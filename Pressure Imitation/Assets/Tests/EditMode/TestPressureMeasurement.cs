using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public class TestPressureMeasurement
{
    private PressureMeasurement _pm;

    [SetUp]
    public void Setup()
    {
        _pm = new GameObject().AddComponent<PressureMeasurement>();
        _pm.Initialize();
    }

    [TearDown]
    public void Teardown()
    {
        if (_pm != null)
            Object.DestroyImmediate(_pm.gameObject);
    }

    // --- ConvertPressure ---

    [TestCase("МПа", "МПа", 1.0f, 1.0f)]
    [TestCase("МПа", "кгс/см²", 1.0f, 10.1972f)]
    [TestCase("МПа", "bar", 1.0f, 10f)]
    [TestCase("МПа", "psi", 1.0f, 145.038f)]
    [TestCase("кгс/см²", "МПа", 1.0f, 0.0980665f)]
    [TestCase("bar", "МПа", 1.0f, 0.1f)]
    [TestCase("psi", "МПа", 1.0f, 0.00689476f)]
    [TestCase("bar", "psi", 1.0f, 14.5038f)]
    [TestCase("psi", "bar", 1.0f, 0.0689476f)]
    [TestCase("кгс/см²", "bar", 0.980665f, 0.961704f)]
    public void ConvertPressure_CorrectConversion(string from, string to, float value, float expected)
    {
        float result = _pm.ConvertPressure(value, from, to);
        Assert.AreEqual(expected, result, 0.001f);
    }

    [Test]
    public void ConvertPressure_AcceptsKgsCm2Alias()
    {
        float result = _pm.ConvertPressure(1f, "кгс/см2", "МПа");
        Assert.AreEqual(0.0980665f, result, 0.001f);
    }

    [Test]
    public void ConvertPressure_UnknownFromUnit_IsRejected()
    {
        Assert.Throws<System.ArgumentException>(() => _pm.ConvertPressure(5f, "unknown", "МПа"));
    }

    [Test]
    public void ConvertPressure_UnknownToUnit_IsRejected()
    {
        Assert.Throws<System.ArgumentException>(() => _pm.ConvertPressure(5f, "МПа", "unknown"));
    }

    [Test]
    public void ConvertPressure_ZeroValue_ReturnsZero()
    {
        float result = _pm.ConvertPressure(0f, "МПа", "psi");
        Assert.AreEqual(0f, result);
    }

    // --- CycleUnits ---

    [Test]
    public void CycleUnits_CyclesThroughAllUnits()
    {
        Assert.AreEqual("МПа", _pm.GetCurrentUnit());
        _pm.CycleUnits();
        Assert.AreEqual("кгс/см²", _pm.GetCurrentUnit());
        _pm.CycleUnits();
        Assert.AreEqual("bar", _pm.GetCurrentUnit());
        _pm.CycleUnits();
        Assert.AreEqual("psi", _pm.GetCurrentUnit());
        _pm.CycleUnits();
        Assert.AreEqual("кПа", _pm.GetCurrentUnit());
        _pm.CycleUnits();
        Assert.AreEqual("МПа", _pm.GetCurrentUnit());
    }

    [Test]
    public void SetUnit_SetsCorrectUnit()
    {
        _pm.SetUnit("psi");
        Assert.AreEqual("psi", _pm.GetCurrentUnit());
        Assert.AreEqual(3, _pm.GetCurrentUnitIndex());
    }

    [Test]
    public void SetUnit_UnknownUnit_StaysAtCurrent()
    {
        _pm.SetUnit("MPa");
        Assert.AreEqual("МПа", _pm.GetCurrentUnit());
    }

    [Test]
    public void GetAllUnits_ReturnsCommaSeparatedList()
    {
        string units = _pm.GetAllUnits();
        Assert.AreEqual("МПа,кгс/см²,bar,psi,кПа", units);
    }

    // --- IsPressureInRange ---

    [Test]
    public void IsPressureInRange_ValueInRange_ReturnsTrue()
    {
        _pm.CurrentPressure = 5f;
        Assert.IsTrue(_pm.IsPressureInRange(0f, 10f));
    }

    [Test]
    public void IsPressureInRange_ValueBelowMin_ReturnsFalse()
    {
        _pm.CurrentPressure = -1f;
        Assert.IsFalse(_pm.IsPressureInRange(0f, 10f));
    }

    [Test]
    public void IsPressureInRange_ValueAboveMax_ReturnsFalse()
    {
        _pm.CurrentPressure = 11f;
        Assert.IsFalse(_pm.IsPressureInRange(0f, 10f));
    }

    [Test]
    public void IsPressureInRange_ValueAtBoundary_ReturnsTrue()
    {
        _pm.CurrentPressure = 10f;
        Assert.IsTrue(_pm.IsPressureInRange(0f, 10f));
    }

    // --- CurrentPressure averaging ---

    [Test]
    public void CurrentPressure_SingleValue_ReturnsValue()
    {
        _pm.CurrentPressure = 3.14f;
        Assert.AreEqual(3.14f, _pm.CurrentPressure, 0.001f);
    }

    [Test]
    public void CurrentPressure_Default_ReturnsZero()
    {
        Assert.AreEqual(0f, _pm.CurrentPressure);
    }

    // --- State management ---

    [Test]
    public void IsActive_AfterStart_ReturnsTrue()
    {
        Assert.IsFalse(_pm.IsActive());
        _pm.StartMeasurement();
        Assert.IsTrue(_pm.IsActive());
    }

    [Test]
    public void IsActive_AfterStop_ReturnsFalse()
    {
        _pm.StartMeasurement();
        _pm.StopMeasurement();
        Assert.IsFalse(_pm.IsActive());
    }

    // --- Pressure manipulation ---

    [Test]
    public void AddPressure_IncreasesValue()
    {
        _pm.AddPressure(5f);
        _pm.AddPressure(3f);
        Assert.AreEqual(8f, _pm.CurrentPressure, 0.001f);
    }

    [Test]
    public void AddPressure_DoesNotGoBelowZero()
    {
        _pm.CurrentPressure = 2f;
        _pm.ReleasePressure(5f);
        Assert.AreEqual(0f, _pm.CurrentPressure);
    }

    [Test]
    public void ResetPressure_SetsToZero()
    {
        _pm.CurrentPressure = 10f;
        _pm.ResetPressure();
        Assert.AreEqual(0f, _pm.CurrentPressure);
    }
}
