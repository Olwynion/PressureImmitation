using NUnit.Framework;
using UnityEngine;
using ThreeD;
using System.Reflection;

public class TestPressureReadout
{
    [TestCase(PressureReadout.Unit.MPa, 0.3f)]
    [TestCase(PressureReadout.Unit.KgfPerCm2, 3.05916f)]
    public void DifferentReadouts_ConvertSameStandPressure(PressureReadout.Unit unit, float expected)
    {
        var source = new GameObject("Pressure source");
        var instrument = new GameObject("Readout");
        try
        {
            var pressure = source.AddComponent<PressureController>();
            pressure.SetPressureDirectly(3f);
            var readout = instrument.AddComponent<PressureReadout>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(PressureReadout).GetField("_pressure", flags).SetValue(readout, pressure);
            typeof(PressureReadout).GetField("_unit", flags).SetValue(readout, unit);
            Assert.AreEqual(expected, readout.Reading, 0.0001f);
        }
        finally { Object.DestroyImmediate(source); Object.DestroyImmediate(instrument); }
    }
}
