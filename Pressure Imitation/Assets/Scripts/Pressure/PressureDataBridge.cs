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
        private IKCSU260.Menu.MenuSystem _menuSystem;
        public float SensorPressure { get; private set; }
        public float ReferencePressure { get; private set; }
        public bool HasSample { get; private set; }

        // То, что читает MainController
        public float CurrentPressureMPa { get; private set; } // эталон в МПа
        public float CurrentCurrent    { get; private set; }  // ток ПД в мА

        private void Start()
        {
            _menuSystem = FindObjectOfType<IKCSU260.Menu.MenuSystem>();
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
                    var data = _menuSystem != null ? _menuSystem.GetCalibrationData() : null;
                    if (data == null || data.upperLimit <= data.lowerLimit) return;
                    ReferencePressure = pressureMeasurement.ConvertPressure(pressureInMPa, "МПа", data.testSensorUnit);
                    bool forward = !data.isCalibrationActive || data.currentCalibrationStep < 0 ||
                        data.currentCalibrationStep >= data.calibrationPoints.Count ||
                        !data.calibrationPoints[data.currentCalibrationStep].forwardCompleted;
                    SensorPressure = testSensorEmulator.GetTestSensorReading(ReferencePressure, data.testSensorUnit, forward);
                    float k = (SensorPressure - data.lowerLimit) / (data.upperLimit - data.lowerLimit);
                    CurrentCurrent = 4f + 16f * k;
                    pressureMeasurement.CurrentCurrent = CurrentCurrent;
                    HasSample = true;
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
