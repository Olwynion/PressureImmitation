using NUnit.Framework;

public class TestCalibrationData
{
    private IKCSU260.Menu.MenuSystem.CalibrationData _cd;

    [SetUp]
    public void Setup()
    {
        _cd = new IKCSU260.Menu.MenuSystem.CalibrationData();
    }

    [Test]
    public void DefaultValues_AreCorrect()
    {
        Assert.AreEqual("Электронный ПД", _cd.testSensorType);
        Assert.AreEqual("МПа", _cd.refSensorUnit);
        Assert.AreEqual("кгс/см²", _cd.testSensorUnit);
        Assert.AreEqual("4-20 мА", _cd.outputSignal);
        Assert.AreEqual(0f, _cd.lowerLimit);
        Assert.AreEqual(6f, _cd.upperLimit);
        Assert.IsFalse(_cd.isCalibrationActive);
        Assert.AreEqual(0, _cd.currentCalibrationStep);
    }

    [Test]
    public void ResetCalibration_ClearsPointsAndResetsState()
    {
        _cd.calibrationPoints.Add(new IKCSU260.Menu.MenuSystem.CalibrationPoint());
        _cd.calibrationPoints.Add(new IKCSU260.Menu.MenuSystem.CalibrationPoint());
        _cd.isCalibrationActive = true;
        _cd.currentCalibrationStep = 3;

        _cd.ResetCalibration();

        Assert.AreEqual(0, _cd.calibrationPoints.Count);
        Assert.IsFalse(_cd.isCalibrationActive);
        Assert.AreEqual(0, _cd.currentCalibrationStep);
    }
}
