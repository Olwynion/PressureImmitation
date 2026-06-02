using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IKCSU260.Input
{
    public static class UIInputExtensions
    {
        /// <summary>
        /// Привязывает действие и звук к кнопке с проверкой на null.
        /// </summary>
        public static void Bind(this Button button, Action action, AudioSource sound = null)
        {
            if (button == null) return;

            button.onClick.AddListener(() =>
            {
                if (sound != null && sound.gameObject.activeInHierarchy) 
                    sound.Play();
            
                action?.Invoke();

                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
            });
        }

        /// <summary>
        /// Перегрузка для массива кнопок (например, цифровая клавиатура).
        /// </summary>
        public static void BindArray(this Button[] buttons, Action<int> action, AudioSource sound = null)
        {
            if (buttons == null) return;

            for (int i = 0; i < buttons.Length; i++)
            {
                // Важно: локальная копия переменной для замыкания (closure)
                int index = i; 
                var btn = buttons[i];
            
                if (btn == null) continue;

                btn.onClick.AddListener(() =>
                {
                    if (sound != null && sound.gameObject.activeInHierarchy) 
                        sound.Play();
                
                    action?.Invoke(index);

                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(null);
                });
            }
        }
    }
}