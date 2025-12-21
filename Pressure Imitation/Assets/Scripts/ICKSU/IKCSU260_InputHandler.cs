using System;
using UnityEngine;
using UnityEngine.UI;

public class IKCSU260_InputHandler : MonoBehaviour
{
    [Header("Кнопки управления (6 шт)")]
    [SerializeField] private Button powerButton;
    [SerializeField] private Button backlightButton;
    [SerializeField] private Button archiveButton;
    [SerializeField] private Button specialButton;
    [SerializeField] private Button nextStepButton;
    [SerializeField] private Button fastButton;
    
    [Header("Кнопки навигации и ввода (5 шт)")]
    [SerializeField] private Button enterButton;
    [SerializeField] private Button escapeButton;
    [SerializeField] private Button shiftButton;
    [SerializeField] private Button upButton;
    [SerializeField] private Button downButton;
    
    [Header("Цифровая клавиатура (11 шт)")]
    [SerializeField] private Button[] numericButtons;
    [SerializeField] private Button minusButton;
    
    [Header("Звук")]
    [SerializeField] private AudioSource beepSound;
    
    // События для кнопок
    public event Action OnPowerButton;
    public event Action OnBacklightButton;
    public event Action OnArchiveButton;
    public event Action OnSpecialButton;
    public event Action OnNextStepButton;
    public event Action OnFastButton;
    public event Action OnEnterButton;
    public event Action OnEscapeButton;
    public event Action OnShiftButton;
    public event Action OnUpButton;
    public event Action OnDownButton;
    public event Action<int> OnDigitButton; // 0-9
    public event Action OnMinusButton;
    
    public void Initialize()
    {
        SetupButtonListeners();
    }
    
    private void SetupButtonListeners()
    {
        // Основные кнопки
        powerButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnPowerButton?.Invoke(); 
        });
        
        backlightButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnBacklightButton?.Invoke(); 
        });
        
        archiveButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnArchiveButton?.Invoke(); 
        });
        
        specialButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnSpecialButton?.Invoke(); 
        });
        
        nextStepButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnNextStepButton?.Invoke(); 
        });
        
        fastButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnFastButton?.Invoke(); 
        });
        
        // Навигационные кнопки
        enterButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnEnterButton?.Invoke(); 
        });
        
        escapeButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnEscapeButton?.Invoke(); 
        });
        
        shiftButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnShiftButton?.Invoke(); 
        });
        
        upButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnUpButton?.Invoke(); 
        });
        
        downButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnDownButton?.Invoke(); 
        });
        
        // Цифровая клавиатура
        for (int i = 0; i < numericButtons.Length; i++)
        {
            int digit = i;
            numericButtons[i].onClick.AddListener(() => 
            { 
                PlayBeep(); 
                OnDigitButton?.Invoke(digit); 
            });
        }
        
        minusButton.onClick.AddListener(() => 
        { 
            PlayBeep(); 
            OnMinusButton?.Invoke(); 
        });
    }
    
    private void PlayBeep()
    {
        if (beepSound != null)
            beepSound.Play();
    }
}