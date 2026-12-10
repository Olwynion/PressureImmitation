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
            yield return new WaitForSecondsRealtime(0.2f);
            yield return new WaitForEndOfFrame();
            var camera = Camera.main;
            GameObject background = null;
            if (camera == null)
            {
                background = new GameObject("Acceptance screenshot camera");
                camera = background.AddComponent<Camera>();
                camera.enabled = false;
                camera.cullingMask = 0;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.07f, .08f, .1f);
            }
            var overlays = FindObjectsOfType<Canvas>().Where(c => c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var cameras = overlays.Select(c => c.worldCamera).ToArray();
            var distances = overlays.Select(c => c.planeDistance).ToArray();
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            try
            {
                foreach (var canvas in overlays)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + .1f;
                }
                Canvas.ForceUpdateCanvases();
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(Path.Combine(_output, name + ".png"), texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                for (int i = 0; i < overlays.Length; i++)
                {
                    overlays[i].renderMode = RenderMode.ScreenSpaceOverlay;
                    overlays[i].worldCamera = cameras[i];
                    overlays[i].planeDistance = distances[i];
                }
                RenderTexture.ReleaseTemporary(target);
                Destroy(texture);
                if (background != null) Destroy(background);
            }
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
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--sensor-inspection-only") >= 0)
            {
                yield return CheckSensorHousingsAndConnectionStages();
                yield break;
            }
            Check(_wb.SetTestPressure(), "Hidden pressure command works in an ordinary Player launch");
            if (LabTestControls.Enabled)
            {
                LabTestControls.TryGetPressure(_wb.Session, out float target);
                Check(Mathf.Abs(_pressure.GetPressureInMPa() - target) < .000001f, "Test command sets exact expected pressure");
            }
            _pressure.ResetPressure();
            Check(!_wb.SkipTestHold(), "Hold skip cannot act before the hold phase");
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
            yield return CheckPumpReliefAndMeasurement();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--hint-layout-only") >= 0)
            {
                Stage("Held instrument and pump hint layout checked");
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--connection-layout-only") >= 0)
            {
                _wb.Select(LabKind.Pressure76); _wb.SetJournalOpen(false);
                _iksu.StopInteraction();
                yield return new WaitForSecondsRealtime(1);
                Port(LabPortKind.Pump).Interact(_player.transform);
                yield return Screenshot("connection-table");
                _iksu.Interact(_player.transform);
                yield return new WaitForSecondsRealtime(1);
                yield return Screenshot("connection-held");
                foreach (var port in _wb.Ports.Ports)
                {
                    if (!port.gameObject.activeInHierarchy || !port.CanBeSeenFrom(Camera.main.transform.position)) continue;
                    var marker = port.GetComponentInChildren<MeshRenderer>();
                    Check(marker.enabled, "Unoccluded connector marker is visible: " + port.Title);
                }
                yield break;
            }
            yield return CheckDeviceFeatures();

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
                yield return CheckVisualSizes();
                yield return CorrectCycle();
                yield return Shutdown(true);
                Check(_wb.Session.WorkCompleted, "Measurements and shutdown completed");
                Check(_wb.Session.Verdict == "ГОДЕН", "Healthy instrument verdict is computed correctly");
                yield return Screenshot(kind + "-" + mode + "-completed");
                _wb.SetJournalOpen(false);
                Stage(kind + " / " + mode + " / PASSED");
            }
            Stage("All six standalone cases completed");
            _wb.SetJournalOpen(true);
            var modeButtons = (List<Button>)typeof(LabWorkbench).GetField("_modeButtons", Private).GetValue(_wb);
            LabMode nextMode = _wb.Session.Mode == LabMode.Learning ? LabMode.Assessment : LabMode.Learning;
            modeButtons[(int)nextMode].onClick.Invoke();
            Check(_wb.Session.Mode == nextMode && _wb.Session.Phase == LabPhase.Preparation, "Mode button starts a fresh session after safe shutdown");
            Check(FindObjectsOfType<Transform>().All(t => t.GetComponents<Component>().All(c => c != null)), "No missing scripts in loaded scene");
            Check(_errors.Count == 0, "No runtime errors or exceptions");
        }

        private IEnumerator CheckSensorHousingsAndConnectionStages()
        {
            Stage("Sensor housings and stage-specific connection guidance");
            _wb.Select(LabKind.Pressure76); _wb.SelectMode(LabMode.Learning); _wb.SetJournalOpen(false);
            var inspection = FindObjectOfType<ThreeD.InstrumentInspection>();
            var targets = (ThreeD.InstrumentInspection.Target[])typeof(ThreeD.InstrumentInspection).GetField("_targets", Private).GetValue(inspection);
            foreach (string name in new[] { "PD2 Details", "PD3 Details" })
            {
                var target = targets.First(t => t.Root != null && t.Root.name == name);
                inspection.BeginInspection(target);
                yield return new WaitForSecondsRealtime(1.2f);
                Check(_wb.IsInspectingInstrument && !_wb.Ports.MarkersVisible, "Inspection hides connector guidance: " + name);
                var guide = (GameObject)typeof(LabWorkbench).GetField("_learningCard", Private).GetValue(_wb);
                Check(!guide.activeInHierarchy, "Inspection hides the laboratory instruction card");
                yield return Screenshot(name + "-inspection");
                inspection.EndInspection();
                foreach (float angle in new[] { 0f, -25f, 25f })
                {
                    var close = new ThreeD.InstrumentInspection.Target
                    {
                        Root = target.Root, LocalCenter = target.LocalCenter, LocalUp = target.LocalUp,
                        LocalNormal = Quaternion.AngleAxis(angle, target.LocalUp) * target.LocalNormal,
                        Distance = 2.05f, HitRadius = target.HitRadius
                    };
                    inspection.BeginInspection(close);
                    yield return new WaitForSecondsRealtime(1.2f);
                    Check(_wb.Ports.Ports.Where(p => p.gameObject.activeInHierarchy).All(p => !p.GetComponentInChildren<MeshRenderer>().enabled),
                        "No connector rings during close sensor inspection");
                    yield return Screenshot(name + "-close-" + angle);
                    inspection.EndInspection();
                }
            }
            _wb.ConfigureConnections(true, true, true, true, true, true);
            Check(_wb.Session.Prepare(), "Trial starts after complete assembly");
            yield return new WaitForSecondsRealtime(.4f);
            Check(!_wb.Ports.MarkersVisible, "Trial phase hides connection guidance");
            Check(!_wb.LearningNextAction.Contains("Голубые метки"), "Trial instruction contains no assembly help");
            yield return Screenshot("trial-no-connection-hints");
            _wb.Session.Cancel();
            Check(!_wb.Ports.MarkersVisible, "Completion waits for zero check before showing disconnection targets");
            Check(_wb.Session.CheckFinalZero(0, 0, 0, true), "Final zero state accepted for guidance check");
            _wb.Valves.SetSelectedOpen(false);
            yield return new WaitForSecondsRealtime(.4f);
            Check(_wb.Ports.MarkersVisible && _wb.Ports.IsRelevant(Port(LabPortKind.Sensor)), "Safe disconnection exposes the current line only");
            yield return Screenshot("safe-disconnection-hints");
            _wb.ConfigureConnections(false, false, false, true, false, true);
            yield return new WaitForSecondsRealtime(.4f);
            Check(!_wb.Ports.MarkersVisible, "Disconnected apparatus hides connector guidance again");
        }

        private IEnumerator CheckDeviceFeatures()
        {
            if (!_iksu.IsActive) _iksu.Interact(_player.transform);
            if (!_main.IsPowered) Hardware("powerButton");
            Hardware("escapeButton");
            SelectMenuItem("setup");
            yield return null;
            var lcd = FindObjectOfType<IKCSU260.Display.IKSULcdPresentation>(true);
            var rows = (TextMeshProUGUI[])typeof(IKCSU260.Display.IKSULcdPresentation).GetField("_rows", Private).GetValue(lcd);
            var bands = (Image[])typeof(IKCSU260.Display.IKSULcdPresentation).GetField("_selection", Private).GetValue(lcd);
            Check(rows[4].enabled && rows[4].text == "Настройки" && bands[4].enabled,
                "Scrolled last menu item has its visible label and selection");
            Check(bands[4].transform.GetSiblingIndex() < rows[4].transform.GetSiblingIndex(),
                "Scrolled selection is rendered behind the label");
            yield return Screenshot("iksu-last-menu-item");
            SelectMenuItem("archive"); Hardware("enterButton");
            CollectionAssertArchive();
            SelectMenuItem("ArchivePeriod"); Hardware("enterButton");
            Hardware("shiftButton"); Digit(1); Hardware("enterButton");
            Check(_menu.GetSettings().archivePeriod == 1, "Archive period accepts seconds");
            Hardware("escapeButton");
            SelectMenuItem("measurement"); Hardware("enterButton"); SelectMenuItem("Давление"); Hardware("enterButton");
            Hardware("specialButton"); Digit(2);
            Hardware("escapeButton"); Digit(2);
            Check(_main.GetCurrentState() == MainController.AppState.Measurement, "PROGR assigns a real 1–6 hotkey and recalls measurement");
            int before = _menu.GetArchiveRecords().Count;
            Hardware("archiveButton"); yield return new WaitForSecondsRealtime(1.2f);
            Check(_main.IsArchiveRecording && _menu.GetArchiveRecords().Count >= before + 2, "Periodic archive records without extra REC presses");
            Hardware("escapeButton"); before = _menu.GetArchiveRecords().Count;
            yield return new WaitForSecondsRealtime(1.2f);
            Check(!_main.IsArchiveRecording && _menu.GetArchiveRecords().Count == before, "BACK stops periodic archive");
            _menu.GetSettings().archivePeriod = 0;
            _iksu.StopInteraction(); _wb.Select(LabKind.Pressure76);
        }

        private void CollectionAssertArchive()
        {
            Check(_menu.CurrentNode.GetChildren().Select(n => n.displayName).SequenceEqual(new[] {
                "Просмотр архива", "Станд. объекты", "Польз. объекты", "Период записи", "Зав. номер датч.", "Твнешней среды", "Удаление архива" }),
                "Archive menu follows device manual");
        }

        private IEnumerator CheckVisualSizes()
        {
            if (_wb.Session.Definition.Mechanical)
            {
                _wb.SetJournalOpen(false);
                var camera = Camera.main; var gauge = FindObjectOfType<ThreeD.AnalogGaugeVisual>(true);
                var look = FindObjectOfType<FirstPersonCameraController>(true);
                Check(camera != null && gauge != null, "Camera and analog gauge exist for gaze validation");
                bool wasLook = look != null && look.enabled, held = _iksu.IsActive, wasPlayer = _player.enabled;
                Vector3 position = camera.transform.position; Quaternion rotation = camera.transform.rotation;
                if (held) _iksu.StopInteraction();
                if (look != null) look.enabled = false; _player.enabled = false;
                camera.transform.position = gauge.transform.position - gauge.transform.forward * 2;
                camera.transform.rotation = Quaternion.LookRotation(gauge.transform.forward, gauge.transform.up);
                Physics.SyncTransforms(); yield return new WaitForSecondsRealtime(.4f);
                var value = (TextMeshProUGUI)typeof(LabWorkbench).GetField("_manometerValue", Private).GetValue(_wb);
                Check(ThreeD.ManometerGaze.IsLookingAtDial(camera, gauge.transform) && value.gameObject.activeInHierarchy,
                    "Manometer numeric hint appears when looking directly at its dial");
                yield return Screenshot("manometer-direct-look-" + _wb.Session.Mode);
                camera.transform.rotation = Quaternion.LookRotation(-gauge.transform.forward, gauge.transform.up);
                yield return new WaitForSecondsRealtime(.3f);
                Check(!value.gameObject.activeInHierarchy, "Looking away hides the numeric hint while entry remains available");
                camera.transform.position = position; camera.transform.rotation = rotation;
                if (look != null) look.enabled = wasLook; _player.enabled = wasPlayer;
                if (held) _iksu.Interact(_player.transform); yield return new WaitForSecondsRealtime(.5f);
            }
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(800, 1280) })
            {
                Screen.SetResolution(size.x, size.y, false); yield return new WaitForSecondsRealtime(.4f);
                _wb.SetJournalOpen(false); Canvas.ForceUpdateCanvases();
                yield return Screenshot(_wb.Session.Definition.Number + "-" + _wb.Session.Mode + "-" + size.x + "x" + size.y);
                var guide = (TextMeshProUGUI)typeof(LabWorkbench).GetField("_learningText", Private).GetValue(_wb);
                if (guide.gameObject.activeInHierarchy) { guide.ForceMeshUpdate(); Check(!guide.isTextOverflowing, "Step text fits " + size); }
            }
            Screen.SetResolution(1600, 1000, false); yield return new WaitForSecondsRealtime(.3f);
        }

        private IEnumerator CheckPumpReliefAndMeasurement()
        {
            Stage("Pump relief picking and independent pressure measurement");
            var control = FindObjectOfType<ThreeD.PumpReliefControl>();
            var pump = FindObjectOfType<PumpController>();
            var interaction = FindObjectOfType<InteractionSystem>();
            var camera = Camera.main;
            Check(control != null && _pressure.ReliefValve != null, "Visible relief handle is connected to actual pressure valve");
            _wb.ConfigureConnections(true, true, true, true, true, true);
            _pressure.AdjustPressureMpa(.1f - _pressure.GetPressureInMPa());
            interaction.ActivateTarget(pump, pump.GetInteractionKey());
            yield return new WaitForSecondsRealtime(1);
            Physics.SyncTransforms();
            var screen = camera.WorldToScreenPoint(control.transform.position);
            Check(screen.z > 0 && screen.x > 0 && screen.x < Screen.width && screen.y > 0 && screen.y < Screen.height,
                "Held relief valve is inside the visible frame");
            Check(interaction.ResolveInteractionTarget(camera.ScreenPointToRay(screen)) == control,
                "Mouse ray selects held relief valve rather than pump body");
            interaction.ActivateTarget(control, control.GetInteractionKey());
            Check(pump.IsActive && control.IsActive, "E selects relief without putting pump down");
            control.AdjustOpening(.5f);
            float previous = _pressure.GetPressureInMPa();
            yield return new WaitForSecondsRealtime(.5f);
            Check(_pressure.GetPressureInMPa() < previous - .001f, "Opening actual pump relief reduces pressure");
            control.AdjustOpening(-1);
            previous = _pressure.GetPressureInMPa();
            yield return new WaitForSecondsRealtime(.3f);
            Check(Mathf.Abs(previous - _pressure.GetPressureInMPa()) < .00001f, "Closing relief stops pressure loss");
            yield return Screenshot("pump-relief-held");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--hint-layout-only") >= 0)
            {
                _iksu.Interact(_player.transform);
                yield return new WaitForSecondsRealtime(.5f);
                foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(800, 1280) })
                {
                    Screen.SetResolution(size.x, size.y, false);
                    yield return new WaitForSecondsRealtime(.5f);
                    yield return Screenshot("pump-and-iksu-" + size.x + "x" + size.y);
                }
                _iksu.StopInteraction();
                Screen.SetResolution(1600, 1000, false);
                yield return new WaitForSecondsRealtime(.3f);
            }
            interaction.ActivateTarget(control, control.GetInteractionKey());
            Check(pump.IsActive && !control.IsActive, "Leaving relief control keeps pump held");
            pump.StopInteraction();
            yield return null; Physics.SyncTransforms();
            screen = camera.WorldToScreenPoint(control.transform.position);
            Check(interaction.ResolveInteractionTarget(camera.ScreenPointToRay(screen)) == control,
                "Mouse ray selects relief on the table");
            _pressure.VentTowardsZero(1);
            _wb.ConfigureConnections(true, true, false, true, false, true);
            _iksu.Interact(_player.transform); yield return new WaitForSecondsRealtime(.7f);
            _menu.ResetToMainMenu(); _main.RenderMenu();
            SelectMenuItem("measurement"); Hardware("enterButton");
            SelectMenuItem("Давление"); Hardware("enterButton");
            Check(_main.GetCurrentState() == MainController.AppState.Measurement && _wb.Session.Phase == LabPhase.Preparation &&
                !_menu.GetCalibrationData().isCalibrationActive, "Measurement pressure works without trial or calibration");
            _pressure.AdjustPressureMpa(.1f); yield return new WaitForSecondsRealtime(.8f);
            var measurement = FindObjectOfType<PressureMeasurement>(true);
            Check(Mathf.Abs(measurement.CurrentPressure - .1f) < .001f, "Independent measurement follows reference pressure");
            yield return Screenshot("iksu-independent-pressure");
            _pressure.VentTowardsZero(1); yield return new WaitForSecondsRealtime(.7f);
            Hardware("escapeButton");
            _iksu.StopInteraction();
            _wb.ConfigureConnections(false, false, false, true, false, true);
        }

        private Button HardwareButton(string field)
        {
            return (Button)typeof(InputHandler).GetField(field, Private).GetValue(_input);
        }

        private IEnumerator CheckOutlineOcclusion()
        {
            var valve = _wb.Valves.Branch(_wb.Valves.SelectedIndex); var renderer = valve.GetComponent<Renderer>();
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
            Port(first).Interact(_player.transform);
            Check(Port(second).IsSuggested == !_wb.IsAssessment, "Counterpart highlight follows learning/assessment mode");
            Check(_wb.Ports.Ports.Where(p => p.gameObject.activeInHierarchy && p != Port(second)).All(p => !p.IsSuggested),
                "Only the compatible destination is highlighted");
            Port(second).Interact(_player.transform);
            Check(_wb.Ports.Ports.All(p => !p.IsSuggested), "Connection clears destination highlight");
        }

        private IEnumerator PrepareCase(LabMode mode)
        {
            _wb.Session.SetFault(LabFault.Healthy);
            _wb.SetJournalOpen(false);
            if (!_iksu.IsActive) _iksu.Interact(_player.transform);
            yield return null;
            if (!_main.IsPowered) Hardware("powerButton");
            yield return new WaitForSecondsRealtime(0.7f);
            Check(!_menu.LaboratorySettingsMatch(), "No automatic IKSU configuration");
            if (mode == LabMode.Learning)
            {
                Check(_wb.Ports.IsNextStep(Port(LabPortKind.Pump)) && _wb.Ports.IsNextStep(Port(LabPortKind.Collector)),
                    "Learning highlights both ends of the first required connection");
                Port(LabPortKind.Pump).Interact(_player.transform);
                Check(Port(LabPortKind.Collector).IsSuggested, "Correct collector socket is highlighted for the hose");
                yield return Screenshot(_wb.Session.Definition.Number + "-connection-destination");
                Port(LabPortKind.Pump).Interact(_player.transform);
            }
            if (mode == LabMode.Assessment)
            {
                Check(_wb.Ports.Ports.All(p => !_wb.Ports.IsNextStep(p)), "Assessment does not reveal the correct wiring pair");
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
            var bounds = valve.GetComponent<Renderer>().bounds;
            Physics.SyncTransforms();
            var interaction = FindObjectOfType<InteractionSystem>();
            Check(interaction.ResolveInteractionTarget(new Ray(bounds.center + Vector3.right * .8f, Vector3.left)) == valve,
                "Selected stand valve is hit by the real pointer ray");
            valve.OnHoverEnter(); Check(valve.GetComponent<global::Outline>().enabled, "Selected stand valve highlights on hover"); valve.OnHoverExit();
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
            yield return VerifyValveFlow();
            valve.SetClosureDegree(0.98f);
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
            Check(_menu.GetCalibrationData().isCalibrationActive, "IKSU enters verification after physical setup confirmation");
            var sessionBeforeBack = _wb.Session;
            int indexBeforeBack = sessionBeforeBack.Index;
            Hardware("escapeButton");
            Check(sessionBeforeBack.Phase == LabPhase.Forward && _menu.GetCalibrationData().isCalibrationActive,
                "BACK leaves verification without cancelling the laboratory");
            SelectMenuItem("measurement"); Hardware("enterButton"); SelectMenuItem("Давление"); Hardware("enterButton");
            yield return new WaitForSecondsRealtime(.2f);
            var guide = (GameObject)typeof(LabWorkbench).GetField("_learningCard", Private).GetValue(_wb);
            Check(guide.activeSelf == (mode == LabMode.Learning), "Learning progress remains visible during pressure measurement");
            if (mode == LabMode.Learning)
                Check(_wb.LearningNextAction.Contains("вернитесь") && _wb.LearningNextAction.Contains("Поверка ПД"),
                    "Hint outside verification explains where to resume point recording");
            Hardware("escapeButton"); SelectMenuItem("calibration"); Hardware("enterButton");
            Check(_main.GetCurrentState() == MainController.AppState.CalibrationProcess && _wb.Session == sessionBeforeBack &&
                _wb.Session.Index == indexBeforeBack, "Returning to verification resumes the same step and session");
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
            for (int i = 0; i < previous.Length + _menu.GetSettings().precision + 2; i++) Hardware("shiftButton");
            string cleared = (string)typeof(MainController).GetField("currentInput", Private).GetValue(_main);
            if (cleared.StartsWith("-") != (value < 0)) Hardware("minusButton");
            float scaled = Mathf.Abs(value) * Mathf.Pow(10, _menu.GetSettings().precision);
            foreach (char digit in scaled.ToString("0", CultureInfo.InvariantCulture)) Digit(digit - '0');
        }

        private IEnumerator ConfigureIksu()
        {
            var d = _wb.Session.Definition;
            _wb.SetJournalOpen(false);
            SelectMenuItem("calibration"); Hardware("enterButton");
            SelectMenuItem(d.Mechanical ? "Механический ПД" : "Электронный ПД"); Hardware("enterButton");
            Check(_menu.CurrentNode.id == "Эталонный датчик", "Real sequential reference-unit dialogue");
            SelectMenuItem(d.ReferenceUnit); Hardware("enterButton");
            if (!d.Mechanical)
            {
                Check(_menu.CurrentNode.id == "Единицы поверяемого", "Electronic DUT unit follows reference unit");
                SelectMenuItem(d.Unit); Hardware("enterButton");
                SelectMenuItem("4-20 мА"); Hardware("enterButton");
                Check((bool)typeof(MainController).GetField("editingUpperLimit", Private).GetValue(_main), "Upper limit edited first, as on real IKSU");
                Number(d.Lower); Hardware("downButton"); Number(d.Lower); Hardware("enterButton");
                Check(_main.GetCurrentState() == MainController.AppState.RangeSetup, "Equal limits rejected without committing");
                Hardware("escapeButton");
                Check(_menu.CurrentNode.id == "Выходной сигнал", "BACK cancels range input and returns to the previous dialogue");
                Check(_menu.GetCalibrationData().lowerLimit == 0f && _menu.GetCalibrationData().upperLimit == 1f, "Cancelled limits do not modify saved settings");
                SelectMenuItem("4-20 мА"); Hardware("enterButton");
                Number(d.Upper); Hardware("downButton"); Number(d.Lower); Hardware("enterButton");
            }
            Check(_menu.LaboratorySettingsMatch(), "Manual sequential setup matches assignment");
            yield return null;
        }

        private IEnumerator VerifyValveFlow()
        {
            var valve = _wb.Valves.Branch(_wb.Valves.SelectedIndex);
            foreach (float opening in new[] { 1f, 0.5f, 0f })
            {
                valve.SetClosureDegree(1f - opening);
                _pressure.AdjustPressureMpa(0.1f - _pressure.GetPressureInMPa());
                yield return null;
                float initial = _pressure.GetPressureInMPa();
                float trapped = _wb.Valves.SelectedPressure;
                float start = Time.time;
                while (Time.time - start < 0.35f) yield return null;
                float rate = (initial - _pressure.GetPressureInMPa()) / (Time.time - start);
                Check(Mathf.Abs(rate) < 0.00001f, "Sensor branch does not vent pressure at opening: " + opening);
                if (opening == 0f) Check(Mathf.Abs(_wb.Valves.SelectedPressure - trapped) < 0.00001f, "Closed sensor retains trapped pressure");
            }
            valve.SetClosureDegree(0.98f);
            _pressure.VentTowardsZero(1f);
            yield return null;
        }

        private IEnumerator RegulateHold(float value, float duration)
        {
            float target = LabDefinition.Convert(value, _wb.Session.Definition.Unit, "МПа");
            float start = Time.realtimeSinceStartup;
            do
            {
                _pressure.AdjustPressureMpa(target - _pressure.GetPressureInMPa());
                yield return null;
            } while (Time.realtimeSinceStartup - start < duration && _wb.Session.Phase == LabPhase.Hold);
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
                _wb.SetJournalOpen(false); _wb.FocusManometerReading();
                var input = (TMP_InputField)typeof(LabWorkbench).GetField("_quickReading", Private).GetValue(_wb);
                input.text = _bridge.SensorPressure.ToString("0.00", CultureInfo.InvariantCulture);
                Check(!_wb.IsJournalOpen && _wb.HasManualReading, "Mechanical reading entered without opening journal");
                input.onSubmit.Invoke(input.text); input.DeactivateInputField();
                return;
            }
            Hardware("archiveButton");
        }

        private IEnumerator IncorrectCycle()
        {
            var s = _wb.Session; var d = s.Definition;
            yield return SetPressure(d.Target(0)); Record();
            Check(RecordedCount() == 1, "First point recorded");
            yield return SetPressure(d.Target(1) - d.TargetTolerance * 3); Record();
            Check(RecordedCount() == 1, "Unreached point cannot be recorded");
            yield return SetPressure(d.Target(1) - d.TargetTolerance * 2);
            yield return SetPressure((d.Target(0) + d.Target(1)) * 0.5f);
            yield return SetPressure(d.Target(1)); Record();
            Check(RecordedCount() == 1, "Reversal during forward pass blocks recording");
            Port(LabPortKind.Interface).Interact(_player.transform); yield return null;
            Check(s.Phase == LabPhase.Preparation && RecordedCount() == 0, "Breaking circuit invalidates measurements");
            Connect(LabPortKind.Reference, LabPortKind.Interface);
            Journal(5); Journal(15);
            Check(s.Phase != LabPhase.Cancelled, "New cycle waits for confirmation");
            var decision = (GameObject)typeof(LabWorkbench).GetField("_decision", Private).GetValue(_wb);
            decision.GetComponentsInChildren<Button>().First(b => b.name == "Подтвердить").onClick.Invoke();
            Check(s.Phase == LabPhase.Cancelled, "New-cycle action aborts and opens safe shutdown");
            var modeButtons = (List<Button>)typeof(LabWorkbench).GetField("_modeButtons", Private).GetValue(_wb);
            LabMode originalMode = s.Mode;
            modeButtons[1 - (int)originalMode].onClick.Invoke();
            var prompt = (GameObject)typeof(LabWorkbench).GetField("_modePrompt", Private).GetValue(_wb);
            Check(prompt.activeSelf && s.Mode == originalMode, "Mode button explains required shutdown instead of remaining unresponsive");
            prompt.GetComponentsInChildren<Button>().First(b => b.name == "Продолжить работу").onClick.Invoke();
            Check(!prompt.activeSelf && s.Mode == originalMode, "Cancelling mode change preserves the current session");
        }

        private IEnumerator CorrectCycle()
        {
            var s = _wb.Session; var d = s.Definition;
            for (int i = 0; i < d.PointCount; i++)
            {
                if (i == 1)
                {
                    yield return SetPressure(d.Target(i) - d.TargetTolerance * 4);
                    Check(!s.TargetReached, "Next point starts unreached");
                    yield return SetPressure(d.Target(i) + d.TargetTolerance * 4);
                    Check(s.TargetReached, "Crossing a point latches its reached state");
                    yield return SetPressure(d.Target(i) + d.TargetTolerance * 2);
                    Check(s.TargetReached, "Reached state survives pressure drift before REC");
                }
                else
                yield return SetPressure(d.Target(i));
                if (d.Kind == LabKind.Vacuum77 && i == 0)
                {
                    _pressure.SetVacuumMode(false); int before = RecordedCount(); Record();
                    Check(RecordedCount() == before, "Wrong pump mode blocks vacuum record"); _pressure.SetVacuumMode(true);
                }
                Record(); Check(s.Rows[i].ForwardDone, "Forward point recorded: " + i);
                if (i == 0)
                {
                    var snapshot = JsonUtility.FromJson<LabProgressFile>(JsonUtility.ToJson(_wb.CaptureProgress()));
                    int savedIndex = s.Index;
                    _wb.RestoreProgress(snapshot); s = _wb.Session;
                    Check(s.Index == savedIndex && s.Rows[0].ForwardDone && s.ConnectionsReady,
                        "Serialized session restores recorded point, configuration and physical connections");
                    int nextIndex = s.Index;
                    Hardware("escapeButton");
                    Check(s.Rows[0].ForwardDone && s.Phase == LabPhase.Forward, "BACK preserves an already recorded point");
                    SelectMenuItem("calibration"); Hardware("enterButton");
                    Check(_main.GetCurrentState() == MainController.AppState.CalibrationProcess && s.Index == nextIndex &&
                        s.Rows[0].ForwardDone, "Verification resumes after the recorded point without repeating setup");
                }
            }
            Check(s.Phase == LabPhase.Hold, "Upper-limit hold is required");
            int recorded = RecordedCount(); Record(); Check(RecordedCount() == recorded, "Recording during hold is rejected");
            yield return SetPressure(d.HoldPressure); yield return RegulateHold(d.HoldPressure, 1.5f);
            Check(s.HoldElapsed > 0, "Hold accumulates using Player frame time");
            yield return SetPressure(d.HoldPressure - d.TargetTolerance * 3);
            Check(s.HoldElapsed == 0, "Pressure departure resets continuous hold");
            yield return SetPressure(d.HoldPressure);
            if (LabTestControls.Enabled)
            {
                Check(_wb.SkipTestHold(), "Hidden test command skips hold after forward points");
                Check(s.Phase == LabPhase.Backward && s.HoldElapsed >= d.HoldSeconds && RecordedCount() == recorded,
                    "Test hold skip starts backward pass without recording any points");
            }
            else
            {
                Check(!_wb.SkipTestHold(), "Ordinary launch cannot skip the five-minute hold");
                Stage(d.Number + " / " + s.Mode + " / real-time hold x10");
                float started = Time.realtimeSinceStartup;
                yield return RegulateHold(d.HoldPressure, 40f);
                Check(s.Phase == LabPhase.Backward && Time.realtimeSinceStartup - started >= 28,
                    "300 educational seconds require approximately 30 real seconds at x10");
            }
            for (int i = d.PointCount - 1; i >= 0; i--)
            {
                yield return SetPressure(d.Target(i)); Record(); Check(s.Rows[i].BackwardDone, "Backward point recorded: " + i);
            }
            Check(s.Complete && !s.WorkCompleted, "Last point completes measurements but not shutdown");
            Check(!s.FinalConclusionReady && s.Verdict.StartsWith("ПРЕДВАРИТЕЛЬНО") && !s.Verdict.Contains("ГОДЕН"),
                "Completed measurements cannot produce a final verdict before zero and shutdown");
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
            Check(File.ReadAllText(draft).Contains("Предварительное заключение"), "Draft identifies its conclusion as preliminary");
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
            Check(!s.FinalConclusionReady && !s.Verdict.Contains("ГОДЕН"), "Zero check alone cannot finalize the verdict");
            _wb.Valves.SetSelectedOpen(false); yield return null;
            if (!s.Definition.Mechanical) Port(LabPortKind.Sensor).Interact(_player.transform);
            Port(LabPortKind.Interface).Interact(_player.transform); Port(LabPortKind.Pump).Interact(_player.transform);
            Check(!_wb.FinishWork(), "Finish requires IKSU power off");
            _wb.SetJournalOpen(false); Hardware("powerButton"); yield return null;
            Hardware("powerButton"); yield return null;
            Check(_main.GetCurrentState() == MainController.AppState.PressureVerification,
                "Power-on restores the previous verification mode without restarting the laboratory");
            Hardware("escapeButton");
            Check(_menu.CurrentNode.id == "root", "BACK exits working mode to main menu");
            Hardware("powerButton"); yield return null;
            if (complete) s.SetStudentConclusion(s.MeasuredCharacteristicsWithinTolerance ? "ГОДЕН" : "НЕ ГОДЕН");
            _wb.OpenCompletion(); Check(_wb.FinishWork(), "Safe shutdown completes");
            Check(s.FinalConclusionReady == complete, "Final conclusion requires a full cycle and safe completion");
            Check(s.WorkCompleted == complete, "Aborted and completed procedures remain distinct");
            string html = _wb.SavePrintableProtocol(false);
            Check(File.Exists(html) && File.Exists(Path.ChangeExtension(html, ".csv")), "Standalone writes CSV and printable protocol");
            File.Copy(html, Path.Combine(_output, prefix + ".html"), true);
            File.Copy(Path.ChangeExtension(html, ".csv"), Path.Combine(_output, prefix + ".csv"), true);
            yield return Screenshot(prefix);
            if (complete)
            {
                FindObjectsOfType<Button>().First(b => b.name == "Обоснование").onClick.Invoke();
                yield return Screenshot(prefix + "-reasons");
                var reason = FindObjectsOfType<TextMeshProUGUI>().First(t => t.name == "Completion status");
                reason.ForceMeshUpdate(); Check(!reason.isTextOverflowing && reason.text.Contains("Ноль:") && reason.text.Contains("γmax"),
                    "Reason panel fits and explains zero and measured errors");
                FindObjectsOfType<Button>().First(b => b.name == "Обоснование").onClick.Invoke();
                FindObjectsOfType<Button>().First(b => b.name == "Баллы").onClick.Invoke();
                yield return Screenshot(prefix + "-score");
                var score = FindObjectsOfType<TextMeshProUGUI>().First(t => t.name == "Score breakdown");
                score.ForceMeshUpdate(); Check(!score.isTextOverflowing && score.text.Contains("не процент готовности"),
                    "Score criteria distinguish points from completion and fit on screen");
                FindObjectsOfType<Button>().First(b => b.name == "Баллы").onClick.Invoke();
            }
            _wb.SetJournalOpen(false); _iksu.StopInteraction();
        }
    }
}
