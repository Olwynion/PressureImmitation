using System;
using UnityEngine;
using UnityEngine.UI;

namespace IKCSU260.Input
{
    public class InputHandler : MonoBehaviour
    {
        [Header("Кнопки управления")]
        [SerializeField] private Button powerButton;
        [SerializeField] private Button backlightButton;
        [SerializeField] private Button archiveButton;
        [SerializeField] private Button specialButton;
        [SerializeField] private Button nextStepButton;
        [SerializeField] private Button fastButton;
    
        [Header("Кнопки навигации")]
        [SerializeField] private Button enterButton;
        [SerializeField] private Button escapeButton;
        [SerializeField] private Button shiftButton;
        [SerializeField] private Button upButton;
        [SerializeField] private Button downButton;
    
        [Header("Цифровая клавиатура")]
        [SerializeField] private Button[] numericButtons; // 0-9
        [SerializeField] private Button minusButton;
    
        [Header("Аудио")]
        [SerializeField] private AudioSource beepSound;
    
        // События (API осталось без изменений)
        public event Action OnAnyButton;
        public bool SoundEnabled { get; set; } = true;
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
    
        public event Action<int> OnDigitButton;
        public event Action OnMinusButton;
    
        public void SetSound(bool enabled) { if (beepSound != null) beepSound.mute = !enabled; }

        public void Initialize()
        {
            RemoveAllListeners(); 
        
            SetupButtonListeners();
        }
    
        private void SetupButtonListeners()
        {
            // Управление
            powerButton.Bind(() => { OnAnyButton?.Invoke(); OnPowerButton?.Invoke(); }, beepSound);
            backlightButton.Bind(() => { OnAnyButton?.Invoke(); OnBacklightButton?.Invoke(); }, beepSound);
            archiveButton.Bind(() => { OnAnyButton?.Invoke(); OnArchiveButton?.Invoke(); }, beepSound);
            specialButton.Bind(() => { OnAnyButton?.Invoke(); OnSpecialButton?.Invoke(); }, beepSound);
            nextStepButton.Bind(() => { OnAnyButton?.Invoke(); OnNextStepButton?.Invoke(); }, beepSound);
            fastButton.Bind(() => { OnAnyButton?.Invoke(); OnFastButton?.Invoke(); }, beepSound);
        
            // Навигация
            enterButton.Bind(() => { OnAnyButton?.Invoke(); OnEnterButton?.Invoke(); }, beepSound);
            escapeButton.Bind(() => { OnAnyButton?.Invoke(); OnEscapeButton?.Invoke(); }, beepSound);
            shiftButton.Bind(() => { OnAnyButton?.Invoke(); OnShiftButton?.Invoke(); }, beepSound);
            upButton.Bind(() => { OnAnyButton?.Invoke(); OnUpButton?.Invoke(); }, beepSound);
            downButton.Bind(() => { OnAnyButton?.Invoke(); OnDownButton?.Invoke(); }, beepSound);
        
            // Цифры (специальный метод для массива)
            numericButtons.BindArray((index) => { OnAnyButton?.Invoke(); OnDigitButton?.Invoke(index); }, beepSound);
        
            // Минус
            minusButton.Bind(() => { OnAnyButton?.Invoke(); OnMinusButton?.Invoke(); }, beepSound);
        }

        private void RemoveAllListeners()
        {
            powerButton?.onClick.RemoveAllListeners();
            backlightButton?.onClick.RemoveAllListeners();
            foreach (var button in new[] { archiveButton, specialButton, nextStepButton, fastButton, enterButton, escapeButton, shiftButton, upButton, downButton, minusButton }) button?.onClick.RemoveAllListeners();
            if (numericButtons != null) foreach (var button in numericButtons) button?.onClick.RemoveAllListeners();
        }
    }
}
