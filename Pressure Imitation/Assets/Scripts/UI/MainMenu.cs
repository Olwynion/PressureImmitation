using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject titleText;

    private void Start()
    {
        if (mainPanel == null)
            mainPanel = transform.Find("MainPanel")?.gameObject;
        if (settingsPanel == null)
            settingsPanel = transform.Find("SettingsPanel")?.gameObject;
        if (titleText == null)
            titleText = transform.Find("Title")?.gameObject;

        if (mainPanel != null)
        {
            var startBtn = mainPanel.transform.Find("StartButton")?.GetComponent<Button>();
            if (startBtn != null) startBtn.onClick.AddListener(OnStartGame);

            var settingsBtn = mainPanel.transform.Find("SettingsButton")?.GetComponent<Button>();
            if (settingsBtn != null) settingsBtn.onClick.AddListener(OnOpenSettings);

            var exitBtn = mainPanel.transform.Find("ExitButton")?.GetComponent<Button>();
            if (exitBtn != null) exitBtn.onClick.AddListener(OnQuit);

            mainPanel.SetActive(true);
        }

        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    public void OnStartGame()
    {
        SceneManager.LoadScene("3D Scene");
    }

    public void OnOpenSettings()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        if (titleText != null) titleText.SetActive(false);
    }

    public void OnCloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
        if (titleText != null) titleText.SetActive(true);
    }

    public void OnQuit()
    {
        Application.Quit();
    }
}
