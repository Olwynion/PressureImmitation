using UnityEngine;

public static class SettingsManager
{
    public static float mouseSensitivity = 2f;
    public static float soundVolume = 0.7f;

    public static KeyCode interactKey = KeyCode.E;
    public static KeyCode pumpKey = KeyCode.Space;
    public static KeyCode iksuKey = KeyCode.G;
    public static KeyCode valveRotateLeft = KeyCode.Q;
    public static KeyCode valveRotateRight = KeyCode.R;

    static SettingsManager()
    {
        Load();
    }

    public static void Load()
    {
        mouseSensitivity = PlayerPrefs.GetFloat("MouseSensitivity", 2f);
        soundVolume = PlayerPrefs.GetFloat("SoundVolume", 0.7f);
        interactKey = (KeyCode)PlayerPrefs.GetInt("InteractKey", (int)KeyCode.E);
        pumpKey = (KeyCode)PlayerPrefs.GetInt("PumpKey", (int)KeyCode.Space);
        iksuKey = (KeyCode)PlayerPrefs.GetInt("IKSUKey", (int)KeyCode.G);
        valveRotateLeft = (KeyCode)PlayerPrefs.GetInt("ValveRotateLeft", (int)KeyCode.Q);
        valveRotateRight = (KeyCode)PlayerPrefs.GetInt("ValveRotateRight", (int)KeyCode.R);
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("MouseSensitivity", mouseSensitivity);
        PlayerPrefs.SetFloat("SoundVolume", soundVolume);
        PlayerPrefs.SetInt("InteractKey", (int)interactKey);
        PlayerPrefs.SetInt("PumpKey", (int)pumpKey);
        PlayerPrefs.SetInt("IKSUKey", (int)iksuKey);
        PlayerPrefs.SetInt("ValveRotateLeft", (int)valveRotateLeft);
        PlayerPrefs.SetInt("ValveRotateRight", (int)valveRotateRight);
        PlayerPrefs.Save();
    }

    public static void ResetToDefaults()
    {
        mouseSensitivity = 2f;
        soundVolume = 0.7f;
        interactKey = KeyCode.E;
        pumpKey = KeyCode.Space;
        iksuKey = KeyCode.G;
        valveRotateLeft = KeyCode.Q;
        valveRotateRight = KeyCode.R;
    }
}
