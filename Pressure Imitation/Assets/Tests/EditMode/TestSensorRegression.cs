using NUnit.Framework;
using UnityEngine;

public class TestSensorRegression
{
    [Test]
    public void DisabledNoise_IsStableAndPreservesCalibrationErrors()
    {
        var go = new GameObject();
        try
        {
            var sensor = go.AddComponent<TestSensorEmulator>();
            sensor.SetSensorCharacteristics(0f, 0f, 1f);
            sensor.SetCalibrationErrors(1.02f, 0.05f);
            sensor.SetNoiseEnabled(false);
            for (int i = 0; i < 20; i++)
                Assert.AreEqual(2.09f, sensor.GetTestSensorReading(2f, "МПа", true), 0.00001f);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void BackwardPass_AppliesConfiguredHysteresis()
    {
        var go = new GameObject();
        try
        {
            var sensor = go.AddComponent<TestSensorEmulator>();
            sensor.SetSensorCharacteristics(0f, 1f, 0f);
            sensor.SetCalibrationErrors(1f, 0f);
            sensor.SetNoiseEnabled(false);
            Assert.AreEqual(2f, sensor.GetTestSensorReading(2f, "МПа", true), 0.00001f);
            Assert.AreEqual(2.02f, sensor.GetTestSensorReading(2f, "МПа", false), 0.00001f);
        }
        finally { Object.DestroyImmediate(go); }
    }
}
