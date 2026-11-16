namespace Laboratory
{
    using System;
    using System.IO;
    using UnityEngine;

    public sealed partial class LabWorkbench
    {
        private LabProgressFile _resumeCandidate;
        private GameObject _resumeDialog;
        private float _saveTimer;
        private bool _resumeOffered;
        private bool AcceptanceRun => Array.IndexOf(Environment.GetCommandLineArgs(), "--lab-acceptance") >= 0;
        public string ProgressPath => Path.Combine(Application.persistentDataPath, "LaboratorySession.json");
        private string ProtocolOutputDirectory
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int index = Array.IndexOf(args, "--lab-report-directory");
                if (AcceptanceRun && index >= 0 && index + 1 < args.Length) return Path.Combine(args[index + 1], "Protocols");
                return Path.Combine(Application.persistentDataPath, "LaboratoryProtocols");
            }
        }

        private void InitializePersistence()
        {
            if (AcceptanceRun) return;
            try
            {
                _resumeCandidate = LabProgressFile.Load(ProgressPath);
                if (_resumeCandidate != null && _resumeCandidate.Session.Shutdown) _resumeCandidate = null;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            { _notice = "Сохранённый сеанс не прочитан: " + ex.Message + ". Исходный файл сохранён."; }
        }

        private void TickPersistence()
        {
            if (AcceptanceRun) return;
            if (_resumeCandidate != null && !_resumeOffered && _main.IsInitialized)
            {
                _resumeOffered = true;
                SetJournalOpen(true);
                _resumeDialog = new GameObject("Resume saved laboratory", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                _resumeDialog.transform.SetParent(_sheet.transform, false);
                Anchor(_resumeDialog.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
                _resumeDialog.GetComponent<UnityEngine.UI.Image>().color = new Color32(20, 29, 38, 255);
                Text(_resumeDialog.transform, "Resume explanation", 27, new Vector2(.08f, .42f), new Vector2(.92f, .85f)).text =
                    "Найден незавершённый сеанс ЛР " + LabDefinition.Get(_resumeCandidate.Session.Kind).Number +
                    ".\nПродолжить со схемой, настройками и записанными точками?\nНепрерывная выдержка после перезапуска начинается заново.";
                ButtonAt(_resumeDialog.transform, "Продолжить сеанс", new Vector2(.08f, .22f), new Vector2(.48f, .34f), RestoreSavedProgress);
                ButtonAt(_resumeDialog.transform, "Начать заново", new Vector2(.52f, .22f), new Vector2(.92f, .34f),
                    () => { _resumeCandidate = null; _resumeDialog.SetActive(false); SetJournalOpen(false); SaveProgress(); });
            }
            if (_resumeCandidate != null) return;
            _saveTimer -= Time.unscaledDeltaTime;
            if (_saveTimer <= 0) { _saveTimer = 2f; SaveProgress(); }
        }

        public LabProgressFile CaptureProgress()
        {
            return new LabProgressFile
            {
                Session = Session.Capture(), Calibration = _menu.GetCalibrationData(),
                Settings = _menu.GetSettings(), ClockTicks = _menu.GetSettings().timeOffset.Ticks, MeasurementUnit = _main.MeasurementUnit, Configured = _menu.PressureVerificationConfigured,
                Powered = IsIksuPowered, DeviceMode = (int)_main.GetCurrentState(), PressureMpa = _pressure.GetPressureInMPa(),
                ValveOpening = Valves.SelectedOpenness, BranchPressures = Valves.CapturePressures(),
                ReliefOpening = _pressure.ReliefValve == null ? 0 : _pressure.ReliefValve.GetOpennessDegree(),
                Vacuum = _pressure.VacuumMode, SensorBackward = _sensorBackward, ManualReading = ManualReading, HasManualReading = HasManualReading
            };
        }

        public void SaveProgress()
        {
            if (_menu == null || Session == null || _resumeCandidate != null || AcceptanceRun) return;
            try { LabProgressFile.Save(ProgressPath, CaptureProgress()); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { _notice = "Не удалось сохранить сеанс: " + ex.Message; }
        }

        private void RestoreSavedProgress()
        {
            var saved = _resumeCandidate; _resumeCandidate = null;
            RestoreProgress(saved);
            _resumeDialog.SetActive(false); SetJournalOpen(false); SaveProgress();
        }

        public void RestoreProgress(LabProgressFile saved)
        {
            _pressure.ConfigureLaboratory(saved.Session.Kind == LabKind.Vacuum77);
            Valves.SelectBranch(LabValveBank.BranchFor(saved.Session.Kind));
            _menu.RestoreLaboratory(saved);
            _menu.RestoreDeviceSettings(saved.Settings, saved.ClockTicks);
            _pneumatic = Session.PneumaticConnected; _reference = Session.ReferenceConnected;
            _signal = Session.SignalConnected; _polarity = Session.CorrectPolarity; _valve = Session.ValveOpen;
            Valves.RestorePressures(saved.BranchPressures);
            Valves.Branch(Valves.SelectedIndex).SetClosureDegree(1f - Mathf.Clamp01(saved.ValveOpening));
            _pressure.SetPressureDirectly(saved.PressureMpa * 1000f);
            if (_pressure.ReliefValve != null) _pressure.ReliefValve.SetClosureDegree(1f - Mathf.Clamp01(saved.ReliefOpening));
            _pressure.SetVacuumMode(saved.Vacuum);
            _sensorBackward = saved.SensorBackward; ManualReading = saved.ManualReading; HasManualReading = saved.HasManualReading;
            ApplyConnections(false);
            foreach (var readout in _readouts) readout.RefreshLaboratoryLabels();
            _completion.ResetForSession(); _completion.SyncStudentFromSession();
            _main.RestoreDevice(saved.Powered, saved.DeviceMode);
            _main.RestoreMeasurementUnit(saved.MeasurementUnit);
            _notice = Session.Message;
            RefreshUi();
        }

        private void OnApplicationQuit() => SaveProgress();
        private void OnApplicationPause(bool paused) { if (paused) SaveProgress(); }
    }
}
