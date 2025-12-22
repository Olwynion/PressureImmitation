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
    
        public void Initialize()
        {
            RemoveAllListeners(); 
        
            SetupButtonListeners();
        }
    
        private void SetupButtonListeners()
        {
            // Управление
            powerButton.Bind(() => OnPowerButton?.Invoke(), beepSound);
            backlightButton.Bind(() => OnBacklightButton?.Invoke(), beepSound);
            archiveButton.Bind(() => OnArchiveButton?.Invoke(), beepSound);
            specialButton.Bind(() => OnSpecialButton?.Invoke(), beepSound);
            nextStepButton.Bind(() => OnNextStepButton?.Invoke(), beepSound);
            fastButton.Bind(() => OnFastButton?.Invoke(), beepSound);
        
            // Навигация
            enterButton.Bind(() => OnEnterButton?.Invoke(), beepSound);
            escapeButton.Bind(() => OnEscapeButton?.Invoke(), beepSound);
            shiftButton.Bind(() => OnShiftButton?.Invoke(), beepSound);
            upButton.Bind(() => OnUpButton?.Invoke(), beepSound);
            downButton.Bind(() => OnDownButton?.Invoke(), beepSound);
        
            // Цифры (специальный метод для массива)
            numericButtons.BindArray((index) => OnDigitButton?.Invoke(index), beepSound);
        
            // Минус
            minusButton.Bind(() => OnMinusButton?.Invoke(), beepSound);
        }

        private void RemoveAllListeners()
        {
            powerButton?.onClick.RemoveAllListeners();
            backlightButton?.onClick.RemoveAllListeners();
        }
    }
}
