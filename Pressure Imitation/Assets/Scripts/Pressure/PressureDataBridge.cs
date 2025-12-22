using UnityEngine;

namespace Pressure
{
    public class PressureDataBridge : MonoBehaviour
    {
        [Header("Внешние компоненты")]
        [SerializeField] private PressureController pressureController;   // стенд
        [SerializeField] private PressureMeasurement pressureMeasurement; // модуль измерения ИКСУ
        [SerializeField] private TestSensorEmulator testSensorEmulator;   // поверяемый ПД

        [Header("Настройки")]
        [SerializeField] private float updateInterval = 0.1f;

        private float updateTimer = 0f;

        // То, что читает MainController
        public float CurrentPressureMPa { get; private set; } // эталон в МПа
        public float CurrentCurrent    { get; private set; }  // ток ПД в мА

        private void Start()
        {
            if (pressureController == null)
                pressureController = FindObjectOfType<PressureController>();

            if (pressureMeasurement == null)
                pressureMeasurement = FindObjectOfType<PressureMeasurement>();

            if (testSensorEmulator == null)
                testSensorEmulator = FindObjectOfType<TestSensorEmulator>();
        }

        public void UpdatePressure()
        {
            if (pressureController == null || pressureMeasurement == null) return;

            updateTimer += Time.deltaTime;
            if (updateTimer >= updateInterval)
            {
                // 1) Эталонное давление от стенда (МПа)
                float pressureInMPa = pressureController.GetPressureInMPa();
                CurrentPressureMPa = pressureInMPa;

                // Передаём его в модуль измерения ИКСУ
                pressureMeasurement.SetPressure(pressureInMPa);

                // 2) Поверяемый датчик -> давление ПД и ток
                if (testSensorEmulator != null)
                {
                    // Эталон в единицах ПД (пусть ПД калибруется в кгс/см²)
                    float refKgf = pressureMeasurement.ConvertPressure(
                        pressureInMPa, "МПа", "кгс/см²");

                    // Эмулятор даёт давление ПД (с ошибками, гистерезисом и шумом)
                    float pdPressure = testSensorEmulator.GetTestSensorReading(
                        refKgf,
                        "кгс/см²",
                        true   // прямой ход; на обратном можно передавать false
                    );

                    // Линейная характеристика: 0–6 кгс/см² -> 4–20 мА
                    float k = Mathf.InverseLerp(0f, 6f, pdPressure);
                    CurrentCurrent = 4f + 16f * Mathf.Clamp01(k);
                }
                else
                {
                    CurrentCurrent = 0f;
                }

                updateTimer = 0f;
            }
        }

        // Старый вспомогательный метод, если где-то ещё используется
        public float GetCurrentPressure()
        {
            return pressureController != null ? pressureController.GetPressureInMPa() : 0f;
        }

        public void SetPressureController(PressureController controller)
        {
            if (controller != null)
            {
                pressureController = controller;
                Debug.Log("PressureController установлен в PressureDataBridge");
            }
        }
    }
}
