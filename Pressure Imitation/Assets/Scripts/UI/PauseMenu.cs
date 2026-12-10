using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;

    private ThreeD.InstrumentInspection _inspection;
    private bool isPaused = false;
    private Canvas canvas;
    private Canvas interactionCanvas;
    private PlayerController _playerController;
    private FirstPersonCameraController _cameraController;
    private InteractionSystem _interactionSystem;

    private void Start()
    {
        _inspection = FindObjectOfType<ThreeD.InstrumentInspection>();
        canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;

        var icGO = GameObject.Find("InteractionCanvas");
        if (icGO != null) interactionCanvas = icGO.GetComponent<Canvas>();

        if (pausePanel == null)
            pausePanel = transform.Find("PausePanel")?.gameObject;
        if (settingsPanel == null)
            settingsPanel = transform.Find("SettingsPanel")?.gameObject;

        if (pausePanel != null)
        {
            var resumeBtn = pausePanel.transform.Find("ResumeButton")?.GetComponent<Button>();
            if (resumeBtn != null) resumeBtn.onClick.AddListener(Resume);

            var settingsBtn = pausePanel.transform.Find("SettingsButton")?.GetComponent<Button>();
            if (settingsBtn != null) settingsBtn.onClick.AddListener(OnOpenSettings);

            var exitBtn = pausePanel.transform.Find("ExitButton")?.GetComponent<Button>();
            if (exitBtn != null) exitBtn.onClick.AddListener(OnExitToMainMenu);
        }

        _playerController = FindObjectOfType<PlayerController>();
        _cameraController = FindObjectOfType<FirstPersonCameraController>();
        _interactionSystem = FindObjectOfType<InteractionSystem>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(pauseKey))
        {
            if (_interactionSystem != null)
            {
                if (_interactionSystem.TryCancelConnectionSelection()) return;
                if (_interactionSystem.LastReliefExitFrame == Time.frameCount || Laboratory.LabWorkbench.LastReadingExitFrame == Time.frameCount) return;
                if (_interactionSystem.GetActiveInteractable() is ThreeD.PumpReliefControl relief)
                {
                    relief.StopInteraction(); return;
                }
            }
            if (_inspection != null && _inspection.IsInspecting) { _inspection.EndInspection(); return; }
            if (isPaused)
            {
                if (settingsPanel != null && settingsPanel.activeSelf)
                    OnCloseSettings();
                else
                    Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    public void Pause()
    {
        if (_inspection != null) _inspection.EndInspection();
        isPaused = true;

        if (canvas != null) canvas.enabled = true;
        if (interactionCanvas != null) interactionCanvas.enabled = false;
        if (pausePanel != null) pausePanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;

        // Принудительно закрываем ИКСУ-260, если он активен
        CloseActiveIKSU();
        if (_playerController != null) _playerController.ForceCursorLock(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetPlayerScriptsEnabled(false);
    }

    private void CloseActiveIKSU()
    {
        IKSU_260 iksu = FindObjectOfType<IKSU_260>();
        if (iksu != null && iksu.IsActive)
        {
            iksu.StopInteraction();
        }
    }

    public void Resume()
    {
        isPaused = false;
        if (canvas != null) canvas.enabled = false;
        if (interactionCanvas != null) interactionCanvas.enabled = true;
        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        Time.timeScale = 1f;
        SetPlayerScriptsEnabled(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void SetPlayerScriptsEnabled(bool enable)
    {
        if (_playerController != null) _playerController.enabled = enable;
        if (_cameraController != null) _cameraController.enabled = enable;
        if (_interactionSystem != null) _interactionSystem.enabled = enable;
    }

    public void OnOpenSettings()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void OnCloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    public void OnExitToMainMenu()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("MainMenu");
    }
}
