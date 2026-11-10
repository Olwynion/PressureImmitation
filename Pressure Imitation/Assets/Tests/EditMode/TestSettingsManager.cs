using NUnit.Framework;
using UnityEngine;

public class TestSettingsManager
{
    private readonly string[] _keys = { "MouseSensitivity", "SoundVolume", "InteractKey", "PumpKey", "IKSUKey", "ValveRotateLeft", "ValveRotateRight" };
    private readonly bool[] _existed = new bool[7];
    private readonly float[] _values = new float[7];

    [TearDown]
    public void RestorePreferences()
    {
        for (int i = 0; i < _keys.Length; i++)
        {
            if (!_existed[i]) PlayerPrefs.DeleteKey(_keys[i]);
            else if (i < 2) PlayerPrefs.SetFloat(_keys[i], _values[i]);
            else PlayerPrefs.SetInt(_keys[i], (int)_values[i]);
        }
        PlayerPrefs.Save();
        SettingsManager.Load();
    }

    [SetUp]
    public void Setup()
    {
        for (int i = 0; i < _keys.Length; i++)
        {
            _existed[i] = PlayerPrefs.HasKey(_keys[i]);
            _values[i] = i < 2 ? PlayerPrefs.GetFloat(_keys[i]) : PlayerPrefs.GetInt(_keys[i]);
            PlayerPrefs.DeleteKey(_keys[i]);
        }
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
