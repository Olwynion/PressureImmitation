using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using IKCSU260.Menu;

public class TestCalibrationLogic
{
    private MenuSystem _ms;

    [SetUp]
    public void Setup()
    {
        _ms = new GameObject().AddComponent<MenuSystem>();
        _ms.Initialize();
    }

    [TearDown]
    public void Teardown()
    {
        if (_ms != null)
            Object.DestroyImmediate(_ms.gameObject);
    }

    [Test]
    public void StartCalibrationProcess_Creates7Points()
    {
        _ms.GetCalibrationData().lowerLimit = 0f;
        _ms.GetCalibrationData().upperLimit = 6f;
        _ms.StartCalibrationProcess();
        Assert.AreEqual(7, _ms.GetCalibrationData().calibrationPoints.Count);
        Assert.IsTrue(_ms.GetCalibrationData().isCalibrationActive);
    }

    [Test]
    public void StartCalibrationProcess_PointsAreEvenlySpaced()
    {
        _ms.GetCalibrationData().lowerLimit = 0f;
        _ms.GetCalibrationData().upperLimit = 6f;
        _ms.StartCalibrationProcess();
        var points = _ms.GetCalibrationData().calibrationPoints;
        Assert.AreEqual(0f, points[0].targetPressure, 0.001f);
        Assert.AreEqual(1f, points[1].targetPressure, 0.001f);
        Assert.AreEqual(2f, points[2].targetPressure, 0.001f);
        Assert.AreEqual(3f, points[3].targetPressure, 0.001f);
        Assert.AreEqual(6f, points[6].targetPressure, 0.001f);
    }

    [Test]
    public void SetCalibrationValue_Forward_StoresValues()
    {
        _ms.GetCalibrationData().lowerLimit = 0f;
        _ms.GetCalibrationData().upperLimit = 6f;
        _ms.StartCalibrationProcess();
        _ms.SetCalibrationValue(0f, 0.01f);
        var pt = _ms.GetCalibrationData().calibrationPoints[0];
        Assert.IsTrue(pt.forwardCompleted);
        Assert.AreEqual(0f, pt.referenceValueForward);
        Assert.AreEqual(0.01f, pt.testValueForward);
    }

    [Test]
    public void SetCalibrationValue_IncrementsStep_OnForward()
    {
        _ms.GetCalibrationData().lowerLimit = 0f;
        _ms.GetCalibrationData().upperLimit = 6f;
        _ms.StartCalibrationProcess();
        Assert.AreEqual(0, _ms.GetCalibrationData().currentCalibrationStep);
        _ms.SetCalibrationValue(0f, 0.01f);
        Assert.AreEqual(1, _ms.GetCalibrationData().currentCalibrationStep);
    }

    [Test]
    public void SetCalibrationValue_Backward_StoresValues()
    {
        _ms.GetCalibrationData().lowerLimit = 0f;
        _ms.GetCalibrationData().upperLimit = 6f;
        _ms.StartCalibrationProcess();
        var points = _ms.GetCalibrationData().calibrationPoints;
        foreach (var p in points)
            p.forwardCompleted = true;
        _ms.GetCalibrationData().currentCalibrationStep = points.Count - 1;
        _ms.SetCalibrationValue(6f, 6.12f);
        var pt = points[points.Count - 1];
        Assert.IsTrue(pt.backwardCompleted);
        Assert.AreEqual(6f, pt.referenceValueBackward);
        Assert.AreEqual(6.12f, pt.testValueBackward);
    }

    [Test]
    public void SetCalibrationValue_CalculatesRelativeError()
    {
        _ms.GetCalibrationData().lowerLimit = 0f;
        _ms.GetCalibrationData().upperLimit = 6f;
        _ms.StartCalibrationProcess();
        var points = _ms.GetCalibrationData().calibrationPoints;
        foreach (var p in points)
            p.forwardCompleted = true;
        _ms.GetCalibrationData().currentCalibrationStep = points.Count - 1;
        _ms.SetCalibrationValue(6f, 6.12f);
        var pt = points[points.Count - 1];
        Assert.AreEqual(0.12f, pt.backwardError, 0.001f);
    }

    [Test]
    public void SetCalibrationValue_WhenNotActive_DoesNothing()
    {
        _ms.SetCalibrationValue(1f, 1.1f);
        Assert.AreEqual(0, _ms.GetCalibrationData().calibrationPoints.Count);
    }
}
