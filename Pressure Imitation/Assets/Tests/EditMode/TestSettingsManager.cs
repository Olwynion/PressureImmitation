using NUnit.Framework;
using UnityEngine;

public class TestSettingsManager
{
    [SetUp]
    public void Setup()
    {
        PlayerPrefs.DeleteAll();
        SettingsManager.ResetToDefaults();
    }

    [Test]
    public void DefaultValues_AreCorrect()
    {
        Assert.AreEqual(2f, SettingsManager.mouseSensitivity);
        Assert.AreEqual(0.7f, SettingsManager.soundVolume);
        Assert.AreEqual(KeyCode.E, SettingsManager.interactKey);
        Assert.AreEqual(KeyCode.Space, SettingsManager.pumpKey);
        Assert.AreEqual(KeyCode.G, SettingsManager.iksuKey);
        Assert.AreEqual(KeyCode.Q, SettingsManager.valveRotateLeft);
        Assert.AreEqual(KeyCode.R, SettingsManager.valveRotateRight);
    }

    [Test]
    public void SaveAndLoad_PreservesValues()
    {
        SettingsManager.mouseSensitivity = 5f;
        SettingsManager.soundVolume = 0.5f;
        SettingsManager.interactKey = KeyCode.F;
        SettingsManager.pumpKey = KeyCode.LeftShift;
        SettingsManager.iksuKey = KeyCode.H;
        SettingsManager.valveRotateLeft = KeyCode.A;
        SettingsManager.valveRotateRight = KeyCode.D;

        SettingsManager.Save();

        SettingsManager.ResetToDefaults();

        SettingsManager.Load();

        Assert.AreEqual(5f, SettingsManager.mouseSensitivity);
        Assert.AreEqual(0.5f, SettingsManager.soundVolume);
        Assert.AreEqual(KeyCode.F, SettingsManager.interactKey);
        Assert.AreEqual(KeyCode.LeftShift, SettingsManager.pumpKey);
        Assert.AreEqual(KeyCode.H, SettingsManager.iksuKey);
        Assert.AreEqual(KeyCode.A, SettingsManager.valveRotateLeft);
        Assert.AreEqual(KeyCode.D, SettingsManager.valveRotateRight);
    }

    [Test]
    public void ResetToDefaults_RestoresDefaultValues()
    {
        SettingsManager.mouseSensitivity = 99f;
        SettingsManager.soundVolume = 0f;

        SettingsManager.ResetToDefaults();

        Assert.AreEqual(2f, SettingsManager.mouseSensitivity);
        Assert.AreEqual(0.7f, SettingsManager.soundVolume);
    }

    [Test]
    public void Load_MissingKeys_UsesDefaults()
    {
        SettingsManager.Load();

        Assert.AreEqual(2f, SettingsManager.mouseSensitivity);
        Assert.AreEqual(0.7f, SettingsManager.soundVolume);
    }
}
