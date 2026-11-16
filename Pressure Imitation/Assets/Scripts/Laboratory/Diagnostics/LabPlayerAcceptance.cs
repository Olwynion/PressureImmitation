namespace Laboratory.Diagnostics
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using IKCSU260.Input;
    using IKCSU260.MainController;
    using IKCSU260.Menu;
    using TMPro;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UI;

    // Проверка именно скомпилированного Player. В обычном запуске компонент не создаётся.
    public sealed class LabPlayerAcceptance : MonoBehaviour
    {
        [Serializable]
        private sealed class Report
        {
            public string Status, UnityVersion, BuildGuid, Stage;
            public string[] Checks, Errors;
        }

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<string> _checks = new List<string>();
        private readonly List<string> _errors = new List<string>();
        private string _output, _stage;
        private LabWorkbench _wb;
        private MenuSystem _menu;
        private MainController _main;
        private InputHandler _input;
        private PressureController _pressure;
        private Pressure.PressureDataBridge _bridge;
        private IKSU_260 _iksu;
        private PlayerController _player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Contains("--lab-acceptance")) return;
            var root = new GameObject("Standalone laboratory acceptance");
            DontDestroyOnLoad(root);
            var runner = root.AddComponent<LabPlayerAcceptance>();
            int index = Array.IndexOf(args, "--lab-report-directory");
            runner._output = index >= 0 && index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) :
                Path.Combine(Application.persistentDataPath, "BuildAcceptance");
        }

        private void Start()
        {
            Application.runInBackground = true;
            Directory.CreateDirectory(_output);
            Application.logMessageReceived += CaptureError;
            StartCoroutine(GuardedRun());
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= CaptureError;
        }

        private void CaptureError(string message, string stack, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && _errors.Count < 40)
                _errors.Add(message + "\n" + stack);
        }

        private IEnumerator GuardedRun()
        {
            var stack = new Stack<IEnumerator>(); stack.Push(Run());
            bool failed = false;
            while (stack.Count > 0)
            {
                object instruction = null;
                try
                {
                    var current = stack.Peek();
                    if (!current.MoveNext()) { stack.Pop(); continue; }
                    instruction = current.Current;
                    if (instruction is IEnumerator nested) { stack.Push(nested); continue; }
                }
                catch (Exception exception)
                {
                    _errors.Add(exception.ToString()); failed = true;
                }
                if (failed) break;
                yield return instruction;
            }
            WriteReport(!failed && _errors.Count == 0 ? "PASSED" : "FAILED");
            Debug.Log(!failed && _errors.Count == 0 ? "LAB_PLAYER_ACCEPTANCE_SUCCESS" : "LAB_PLAYER_ACCEPTANCE_FAILED");
            Application.Quit(!failed && _errors.Count == 0 ? 0 : 2);
        }

        private void Stage(string text)
        {
            _stage = text; WriteReport("RUNNING"); Debug.Log("LAB_ACCEPTANCE_STAGE " + text);
        }

        private void Check(bool condition, string text)
        {
            if (!condition) throw new InvalidOperationException(_stage + ": " + text);
            _checks.Add(_stage + " | " + text);
        }

        private void WriteReport(string status)
        {
            File.WriteAllText(Path.Combine(_output, "report.json"), JsonUtility.ToJson(new Report
            {
                Status = status, UnityVersion = Application.unityVersion, BuildGuid = Application.buildGUID,
                Stage = _stage, Checks = _checks.ToArray(), Errors = _errors.ToArray()
            }, true));
            File.WriteAllText(Path.Combine(_output, "report.txt"), status + "\n" + _stage + "\n" +
                string.Join("\n", _checks) + "\nERRORS\n" + string.Join("\n", _errors));
        }

        private IEnumerator Screenshot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_output, name + ".png"));
            yield return new WaitForSecondsRealtime(0.15f);
        }

        private IEnumerator Run()
        {
            Stage("Main menu and scene loading");
            yield return new WaitForSecondsRealtime(2);
            Check(!Application.isEditor, "Runs outside Unity Editor");
            Check(SceneManager.GetActiveScene().name == "MainMenu", "MainMenu is the startup scene");
            yield return Screenshot("main-menu");
            var start = FindObjectsOfType<Button>().First(b => b.name == "StartButton");
            start.onClick.Invoke();
            yield return new WaitForSecondsRealtime(3);
            Check(SceneManager.GetActiveScene().name == "3D Scene", "Start button loads the stand");
            _wb = FindObjectOfType<LabWorkbench>(); _menu = FindObjectOfType<MenuSystem>(true);
            _main = FindObjectOfType<MainController>(true); _input = FindObjectOfType<InputHandler>(true);
            _pressure = FindObjectOfType<PressureController>(); _bridge = FindObjectOfType<Pressure.PressureDataBridge>(true);
            _player = FindObjectOfType<PlayerController>();
            _iksu = FindObjectsOfType<IKSU_260>(true).First(i => i.name == "ИКСУ-260");
            Check(_wb != null && _wb.Ports != null, "Laboratory and physical ports install in Player");
            _iksu.Interact(_player.transform);
            yield return new WaitForSecondsRealtime(2);
            Hardware("powerButton"); yield return new WaitForSecondsRealtime(0.7f);
            Check(_main.IsPowered, "Physical ON/OFF button initializes and powers IKSU");
            yield return Screenshot("iksu-in-hand");
            for (int i = 0; i < _wb.Valves.Count; i++)
            {
                var valve = _wb.Valves.Branch(i); valve.SetSelected(true);
                Check(valve.GetComponent<global::Outline>().OutlineMode == global::Outline.Mode.OutlineVisible, "Valve highlight respects depth: " + i);
            }
            yield return Screenshot("valve-highlights-behind-iksu");
            for (int i = 0; i < _wb.Valves.Count; i++) _wb.Valves.Branch(i).SetSelected(false);
            _iksu.StopInteraction();
            yield return CheckOutlineOcclusion();

            foreach (LabKind kind in Enum.GetValues(typeof(LabKind)))
            foreach (LabMode mode in Enum.GetValues(typeof(LabMode)))
            {
                _wb.Select(kind); Check(_wb.SelectMode(mode), "Mode selected");
                Stage(kind + " / " + mode + " / erroneous actions");
                yield return PrepareCase(mode);
                yield return IncorrectCycle();
                yield return Shutdown(false);
                Journal(15); yield return null;
                Check(_wb.Session.Phase == LabPhase.Preparation && _wb.Session.Mode == mode, "New cycle retains mode after safe shutdown");

                Stage(kind + " / " + mode + " / complete laboratory");
                yield return PrepareCase(mode);
                yield return CorrectCycle();
                yield return Shutdown(true);
                Check(_wb.Session.WorkCompleted, "Measurements and shutdown completed");
                Check(_wb.Session.Verdict == "ГОДЕН", "Healthy instrument verdict is computed correctly");
                yield return Screenshot(kind + "-" + mode + "-completed");
                _wb.SetJournalOpen(false);
                Stage(kind + " / " + mode + " / PASSED");
            }
            Stage("All six standalone cases completed");
            Check(FindObjectsOfType<Transform>().All(t => t.GetComponents<Component>().All(c => c != null)), "No missing scripts in loaded scene");
            Check(_errors.Count == 0, "No runtime errors or exceptions");
        }

        private Button HardwareButton(string field)
        {
            return (Button)typeof(InputHandler).GetField(field, Private).GetValue(_input);
        }

        private IEnumerator CheckOutlineOcclusion()
        {
            var valve = _wb.Valves.Branch(0); var renderer = valve.GetComponent<Renderer>();
            var bounds = renderer.bounds;
            int layer = valve.gameObject.layer; valve.gameObject.layer = 31; valve.SetSelected(true);
            var go = new GameObject("Acceptance occlusion camera"); var camera = go.AddComponent<Camera>(); camera.enabled = false;
            float radius = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            camera.transform.position = bounds.center + Vector3.left * radius * 3;
            camera.transform.LookAt(bounds.center); camera.fieldOfView = 35; camera.nearClipPlane = 0.01f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black; camera.cullingMask = 1 << 31;
            var target = new RenderTexture(512, 512, 24); camera.targetTexture = target;
            yield return null; yield return null;
            int clear = RenderGreen(camera, target, "outline-visible");
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube); blocker.name = "Acceptance opaque blocker"; blocker.layer = 31;
            blocker.transform.position = bounds.center + Vector3.left * radius;
            blocker.transform.localScale = new Vector3(radius * 0.1f, radius * 2, radius * 2);
            var material = new Material(Shader.Find("Unlit/Color")); material.color = Color.gray;
            blocker.GetComponent<Renderer>().sharedMaterial = material;
            yield return null;
            int hidden = RenderGreen(camera, target, "outline-occluded");
            valve.gameObject.layer = layer; valve.SetSelected(false);
            camera.targetTexture = null; target.Release(); Destroy(target); Destroy(go); Destroy(blocker); Destroy(material);
            Check(clear > 20, "Visible valve has a green highlight");
            Check(hidden == 0, "Opaque object fully occludes valve highlight");
        }

        private int RenderGreen(Camera camera, RenderTexture target, string name)
        {
            camera.Render(); var previous = RenderTexture.active; RenderTexture.active = target;
            var texture = new Texture2D(512, 512, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); texture.Apply();
            int green = texture.GetPixels32().Count(c => c.g > 150 && c.r < 90 && c.b < 90);
            File.WriteAllBytes(Path.Combine(_output, name + ".png"), texture.EncodeToPNG());
            RenderTexture.active = previous; Destroy(texture); return green;
        }

        private void Hardware(string field)
        {
            var button = HardwareButton(field);
            Check(button != null && button.gameObject.activeInHierarchy && button.interactable, "IKSU button available: " + field);
            button.onClick.Invoke();
        }

        private void Digit(int digit)
        {
            var buttons = (Button[])typeof(InputHandler).GetField("numericButtons", Private).GetValue(_input);
            Check(buttons[digit] != null, "Digit key available"); buttons[digit].onClick.Invoke();
        }

        private void Journal(int index)
        {
            _wb.SetJournalOpen(true);
            var controls = (List<Button>)typeof(LabWorkbench).GetField("_controls", Private).GetValue(_wb);
            Check(controls[index].interactable, "Journal control enabled: " + index);
            controls[index].onClick.Invoke();
        }

        private void DisabledJournal(int index, string reason)
        {
            _wb.SetJournalOpen(true);
            var controls = (List<Button>)typeof(LabWorkbench).GetField("_controls", Private).GetValue(_wb);
            Check(!controls[index].interactable, reason);
        }

        private LabConnectionPort Port(LabPortKind kind)
        {
            return _wb.Ports.Ports.First(p => p.Kind == kind && p.gameObject.activeInHierarchy);
        }

        private void Connect(LabPortKind first, LabPortKind second)
        {
            Port(first).Interact(_player.transform); Port(second).Interact(_player.transform);
        }

        private IEnumerator PrepareCase(LabMode mode)
        {
            _wb.SetJournalOpen(false);
            if (!_iksu.IsActive) _iksu.Interact(_player.transform);
            yield return null;
            if (!_main.IsPowered) Hardware("powerButton");
            yield return new WaitForSecondsRealtime(0.7f);
            Check(!_menu.LaboratorySettingsMatch(), "No automatic IKSU configuration");
            if (mode == LabMode.Assessment)
            {
                _wb.SetJournalOpen(true);
                var controls = (List<Button>)typeof(LabWorkbench).GetField("_controls", Private).GetValue(_wb);
                foreach (int index in new[] { 0, 1, 2, 4, 12, 13 }) Check(!controls[index].interactable, "Assessment shortcut disabled: " + index);
            }
            Port(LabPortKind.Pump).Interact(_player.transform); Port(LabPortKind.Interface).Interact(_player.transform);
            Check(!_wb.Session.PneumaticConnected && !_wb.Session.ReferenceConnected, "Incompatible port pair rejected");
            Port(LabPortKind.Pump).Interact(_player.transform);
            Connect(LabPortKind.Pump, LabPortKind.Collector); Connect(LabPortKind.Reference, LabPortKind.Interface);
            if (!_wb.Session.Definition.Mechanical) Connect(LabPortKind.Sensor, LabPortKind.Current);
            DisabledJournal(5, "Trial button disabled with selected valve closed");
            Check(_wb.Session.Phase == LabPhase.Preparation, "Closed valve cannot advance trial");
            _wb.SetJournalOpen(false);
            var valve = _wb.Valves.Branch(_wb.Valves.SelectedIndex);
            valve.Interact(_player.transform); valve.SetClosureDegree(0); valve.StopInteraction();
            yield return null;
            Check(_wb.Valves.SelectedOpen, "Selected physical valve opens");
            for (int i = 0; i < _wb.Valves.Count; i++)
                if (i != _wb.Valves.SelectedIndex) Check(_wb.Valves.Branch(i).IsFullyClosed(), "Other branch remains closed: " + i);
            if (!_wb.Session.Definition.Mechanical)
            {
                Journal(3); DisabledJournal(5, "Wrong polarity disables trial");
                Check(_wb.Session.Phase == LabPhase.Preparation, "Wrong polarity prevents trial"); Journal(3);
            }
            Journal(11); Check(_wb.Session.TimeScale == 10, "Explicit educational time x10 selected");
            Journal(5); Check(_wb.Session.Phase == LabPhase.TrialPressure, "Trial starts with assembled circuit");
            _wb.SetJournalOpen(false);
            yield return SetPressure(_wb.Session.Definition.TrialPressure * 0.5f);
            Check(_wb.Session.Phase == LabPhase.TrialPressure, "Insufficient trial pressure does not pass");
            yield return SetPressure(_wb.Session.Definition.TrialPressure);
            Check(_wb.Session.Phase == LabPhase.TrialZero, "Trial requires a return to zero");
            yield return SetPressure(0);
            Check(_wb.Session.Phase == LabPhase.Ready, "Trial and zero completed");
            yield return ConfigureIksu();
            yield return Screenshot(_wb.Session.Definition.Number + "-" + mode + "-configured");
            Hardware("enterButton");
            Check(_menu.GetCalibrationData().isCalibrationActive, "IKSU starts calibration using physical ENTER");
        }

        private void SelectMenuItem(string id)
        {
            for (int i = 0; i < 30; i++)
            {
                if (_menu.GetSelectedItemId() == id) return;
                Hardware("downButton");
            }
            throw new InvalidOperationException("Menu item unavailable: " + id + " in " + _menu.CurrentNode.id);
        }

        private void Choice(string group, string option)
        {
            SelectMenuItem(group); Hardware("enterButton"); SelectMenuItem(option);
            Hardware("enterButton"); Hardware("escapeButton");
        }

        private void Number(float value)
        {
            string previous = (string)typeof(MainController).GetField("currentInput", Private).GetValue(_main);
            for (int i = 0; i < previous.Length; i++) Hardware("shiftButton");
            if (value < 0) Hardware("minusButton");
            foreach (char digit in Mathf.Abs(value).ToString("0", CultureInfo.InvariantCulture)) Digit(digit - '0');
        }

        private IEnumerator ConfigureIksu()
        {
            var d = _wb.Session.Definition;
            _wb.SetJournalOpen(false);
            SelectMenuItem("calibration"); Hardware("enterButton");
            SelectMenuItem("calib_start"); Hardware("enterButton");
            Check(!_menu.GetCalibrationData().isCalibrationActive, "Unconfigured IKSU cannot start");
            Choice("Тип датчика", d.Mechanical ? "Механический ПД" : "Электронный ПД");
            Choice("Эталонный датчик", "bar"); Choice("Единицы поверяемого", d.Unit);
            if (!d.Mechanical) Choice("Выходной сигнал", "0-20 мА");
            SelectMenuItem("calib_range"); Hardware("enterButton");
            Number(d.Lower); Hardware("enterButton");
            Number(d.Lower); Hardware("enterButton");
            Check(_main.GetCurrentState() == MainController.AppState.RangeSetup, "Invalid upper limit is rejected by keypad input");
            Number(d.Upper); Hardware("enterButton");
            SelectMenuItem("calib_start"); Hardware("enterButton");
            Check(!_menu.GetCalibrationData().isCalibrationActive, "Wrong reference unit or signal prevents start");
            Choice("Эталонный датчик", d.ReferenceUnit);
            if (!d.Mechanical) Choice("Выходной сигнал", "4-20 мА");
            SelectMenuItem("calib_start");
            Check(_menu.LaboratorySettingsMatch(), "Manual menu selections and keypad limits match assignment");
            yield return null;
        }

        private IEnumerator SetPressure(float value)
        {
            float target = LabDefinition.Convert(value, _wb.Session.Definition.Unit, "МПа");
            _pressure.SetVacuumMode(value < 0);
            _pressure.AdjustPressureMpa(target - _pressure.GetPressureInMPa());
            yield return null; yield return null;
            _bridge.SampleImmediately();
        }

        private int RecordedCount() => _wb.Session.Rows.Count(r => r.ForwardDone) + _wb.Session.Rows.Count(r => r.BackwardDone);

        private void Record()
        {
            if (_wb.Session.Definition.Mechanical)
            {
                var input = (TMP_InputField)typeof(LabWorkbench).GetField("_manual", Private).GetValue(_wb);
                input.text = _bridge.SensorPressure.ToString("0.00", CultureInfo.InvariantCulture);
            }
            Hardware("nextStepButton");
        }

        private IEnumerator IncorrectCycle()
        {
            var s = _wb.Session; var d = s.Definition;
            yield return SetPressure(d.Target(0)); Record();
            Check(RecordedCount() == 1, "First point recorded");
            yield return SetPressure(d.Target(1) + d.TargetTolerance * 3); Record();
            Check(RecordedCount() == 1, "Off-target record is rejected");
            yield return SetPressure(d.Target(1));
            yield return SetPressure((d.Target(0) + d.Target(1)) * 0.5f);
            yield return SetPressure(d.Target(1)); Record();
            Check(RecordedCount() == 1, "Reversal during forward pass blocks recording");
            Port(LabPortKind.Interface).Interact(_player.transform); yield return null;
            Check(s.Phase == LabPhase.Preparation && RecordedCount() == 0, "Breaking circuit invalidates measurements");
            Connect(LabPortKind.Reference, LabPortKind.Interface);
            Journal(5); Journal(15);
            Check(s.Phase == LabPhase.Cancelled, "New-cycle action aborts and opens safe shutdown");
        }

        private IEnumerator CorrectCycle()
        {
            var s = _wb.Session; var d = s.Definition;
            for (int i = 0; i < d.PointCount; i++)
            {
                yield return SetPressure(d.Target(i));
                if (d.Kind == LabKind.Vacuum77 && i == 0)
                {
                    _pressure.SetVacuumMode(false); int before = RecordedCount(); Record();
                    Check(RecordedCount() == before, "Wrong pump mode blocks vacuum record"); _pressure.SetVacuumMode(true);
                }
                Record(); Check(s.Rows[i].ForwardDone, "Forward point recorded: " + i);
            }
            Check(s.Phase == LabPhase.Hold, "Upper-limit hold is required");
            int recorded = RecordedCount(); Record(); Check(RecordedCount() == recorded, "Recording during hold is rejected");
            yield return SetPressure(d.HoldPressure); yield return new WaitForSecondsRealtime(1.5f);
            Check(s.HoldElapsed > 0, "Hold accumulates using Player frame time");
            yield return SetPressure(d.HoldPressure - d.TargetTolerance * 3);
            Check(s.HoldElapsed == 0, "Pressure departure resets continuous hold");
            yield return SetPressure(d.HoldPressure);
            Stage(d.Number + " / " + s.Mode + " / real-time hold x10");
            float started = Time.realtimeSinceStartup;
            while (s.Phase == LabPhase.Hold && Time.realtimeSinceStartup - started < 40) yield return null;
            Check(s.Phase == LabPhase.Backward && Time.realtimeSinceStartup - started >= 28,
                "300 educational seconds require approximately 30 real seconds at x10");
            for (int i = d.PointCount - 1; i >= 0; i--)
            {
                yield return SetPressure(d.Target(i)); Record(); Check(s.Rows[i].BackwardDone, "Backward point recorded: " + i);
            }
            Check(s.Complete && !s.WorkCompleted, "Last point completes measurements but not shutdown");
        }

        private IEnumerator Shutdown(bool complete)
        {
            var s = _wb.Session;
            _wb.OpenCompletion();
            var fields = FindObjectsOfType<TMP_InputField>(true);
            fields.First(f => f.name == "ФИО студента *").text = "Студент проверки сборки";
            fields.First(f => f.name == "Группа *").text = "ТЕСТ-СБОРКА";
            string prefix = s.Definition.Number + "-" + s.Mode + (complete ? "-complete" : "-aborted");
            string draft = _wb.SavePrintableProtocol(false);
            Check(File.ReadAllText(draft).Contains("ЧЕРНОВИК"), "Draft cannot claim full completion");
            Check(!_wb.FinishWork(), "Premature finish is rejected");
            yield return SetPressure(s.Definition.TrialPressure);
            _wb.Valves.SetSelectedOpen(false); yield return null;
            _pressure.VentTowardsZero(1); yield return null;
            Check(!_wb.CheckFinalZero("0"), "Zero check cannot accept trapped branch pressure");
            Check(!_wb.CanDisconnectPressureLine, "Isolated branch remains pressurized");
            Port(LabPortKind.Pump).Interact(_player.transform);
            Check(s.PneumaticConnected, "Hose cannot disconnect under trapped pressure");
            _wb.Valves.SetSelectedOpen(true); yield return null; _bridge.SampleImmediately();
            string reading = _bridge.SensorPressure.ToString("0.00", CultureInfo.InvariantCulture);
            Check(_wb.CheckFinalZero(reading), "Final zero is measured with live reference");
            yield return SetPressure(s.Definition.TrialPressure);
            Check(!s.ZeroChecked, "New pressure invalidates prior zero check");
            yield return SetPressure(0); reading = _bridge.SensorPressure.ToString("0.00", CultureInfo.InvariantCulture);
            Check(_wb.CheckFinalZero(reading), "Repeated zero check succeeds");
            _wb.Valves.SetSelectedOpen(false); yield return null;
            if (!s.Definition.Mechanical) Port(LabPortKind.Sensor).Interact(_player.transform);
            Port(LabPortKind.Interface).Interact(_player.transform); Port(LabPortKind.Pump).Interact(_player.transform);
            Check(!_wb.FinishWork(), "Finish requires IKSU power off");
            _wb.SetJournalOpen(false); Hardware("powerButton"); yield return null;
            _wb.OpenCompletion(); Check(_wb.FinishWork(), "Safe shutdown completes");
            Check(s.WorkCompleted == complete, "Aborted and completed procedures remain distinct");
            string html = _wb.SavePrintableProtocol(false);
            Check(File.Exists(html) && File.Exists(Path.ChangeExtension(html, ".csv")), "Standalone writes CSV and printable protocol");
            File.Copy(html, Path.Combine(_output, prefix + ".html"), true);
            File.Copy(Path.ChangeExtension(html, ".csv"), Path.Combine(_output, prefix + ".csv"), true);
            yield return Screenshot(prefix);
            _wb.SetJournalOpen(false); _iksu.StopInteraction();
        }
    }
}
