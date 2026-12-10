
namespace Laboratory
{
    using System.Collections.Generic;
    using UnityEngine;

    public enum LabPortKind { Pump, Collector, Reference, Interface, Sensor, Current }

    public sealed class LabConnectionPorts : MonoBehaviour
    {
        private LabWorkbench _workbench;
        private readonly List<LabConnectionPort> _ports = new List<LabConnectionPort>();
        private LabConnectionPort _pending;
        private LabKind _kind;
        private Material _material;
        private Mesh _ring;
        public string Status { get; private set; } = "Наведитесь на разъём и нажмите клавишу взаимодействия";
        public LabConnectionPort Pending => _pending;
        public IReadOnlyList<LabConnectionPort> Ports => _ports;
        public bool IsSuggested(LabConnectionPort port) => _workbench != null && !_workbench.IsAssessment &&
            _pending != null && port != _pending && port.gameObject.activeInHierarchy &&
            Compatible(_pending.Kind, port.Kind) && !IsConnected(port.Kind);

        public void ResetSelection()
        {
            _pending = null;
            Status = "Наведитесь на разъём и нажмите клавишу взаимодействия";
            foreach (var port in _ports) if (port != null) port.RefreshColor();
        }

        public void Initialize(LabWorkbench workbench, ThreeD.FlexibleConnection hose,
            ThreeD.FlexibleConnection signal, Transform referenceOutput, Transform referenceInput,
            Transform vacuumSignal)
        {
            _workbench = workbench;
            _material = new Material(Shader.Find("Unlit/Color"));
            _ring = CreateRing();
            var air = hose.GetAnchors();
            var current = signal.GetAnchors();
            Add(LabPortKind.Pump, "Пневматический выход помпы", air[0], air[1].position - air[0].position);
            Add(LabPortKind.Collector, "Вход коллектора", air[air.Length - 1], air[air.Length - 2].position - air[air.Length - 1].position);
            Add(LabPortKind.Reference, "Цифровой выход ПДЭ", referenceOutput, referenceOutput.up);
            Add(LabPortKind.Interface, "ИКСУ · интерфейс «Инт»", referenceInput, current[1].position - current[0].position);
            Add(LabPortKind.Current, "ИКСУ · измерительный вход тока", current[0], current[1].position - current[0].position);
            Add(LabPortKind.Sensor, "ПД-4 · токовый выход", current[current.Length - 1],
                current[current.Length - 2].position - current[current.Length - 1].position, LabKind.Pressure76);
            Add(LabPortKind.Sensor, "ПД-3 · токовый выход", vacuumSignal, Vector3.back, LabKind.Vacuum77);
            Refresh();
        }

        private void Add(LabPortKind kind, string title, Transform anchor, Vector3 normal, LabKind? laboratory = null)
        {
            if (anchor == null) return;
            var go = new GameObject("Connection · " + title);
            go.transform.position = anchor.position + normal.normalized * 0.08f;
            go.transform.rotation = Quaternion.LookRotation(normal.normalized);
            go.transform.SetParent(anchor, true);
            var hit = go.AddComponent<SphereCollider>(); hit.radius = 0.12f;
            go.AddComponent<MeshFilter>().sharedMesh = _ring;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var port = go.AddComponent<LabConnectionPort>(); port.Initialize(this, kind, title, laboratory, renderer);
            _ports.Add(port);
        }

        public static bool Compatible(LabPortKind first, LabPortKind second)
        {
            return Pair(first, second, LabPortKind.Pump, LabPortKind.Collector) ||
                Pair(first, second, LabPortKind.Reference, LabPortKind.Interface) ||
                Pair(first, second, LabPortKind.Sensor, LabPortKind.Current);
        }

        private static bool Pair(LabPortKind a, LabPortKind b, LabPortKind x, LabPortKind y)
        {
            return a == x && b == y || a == y && b == x;
        }

        public bool IsConnected(LabPortKind kind)
        {
            var session = _workbench.Session;
            if (kind == LabPortKind.Pump || kind == LabPortKind.Collector) return session.PneumaticConnected;
            if (kind == LabPortKind.Reference || kind == LabPortKind.Interface) return session.ReferenceConnected;
            return session.SignalConnected;
        }

        public void Activate(LabConnectionPort port)
        {
            if (!_ports.Contains(port) || !port.gameObject.activeInHierarchy) return;
            if (IsConnected(port.Kind))
            {
                if (port.Kind == LabPortKind.Pump || port.Kind == LabPortKind.Collector)
                {
                    if (!_workbench.CanDisconnectPressureLine)
                    {
                        _workbench.Session.RegisterRejectedAction();
                        Status = _workbench.IsAssessment ? "Отключение под давлением отклонено" : "Сначала сбросьте давление в коллекторе и выбранном приборе";
                        return;
                    }
                }
                SetConnection(port.Kind, false);
                _pending = null; Status = "Соединение отключено"; Refresh(); return;
            }
            if (_pending == port)
            {
                _pending = null; Status = "Выбор разъёма отменён"; Refresh(); return;
            }
            if (_pending == null)
            {
                _pending = port;
                Status = "Выбран: " + port.Title + ". Выберите второй разъём · Esc — отменить";
                Refresh(); return;
            }
            if (!Compatible(_pending.Kind, port.Kind))
            {
                _workbench.Session.RegisterRejectedAction();
                Status = "Разъёмы несовместимы. Выбран: " + _pending.Title;
                return;
            }
            SetConnection(port.Kind, true);
            _pending = null; Status = "Соединение подключено"; Refresh();
        }

        private void SetConnection(LabPortKind kind, bool connected)
        {
            var session = _workbench.Session;
            bool air = session.PneumaticConnected, reference = session.ReferenceConnected, signal = session.SignalConnected;
            if (kind == LabPortKind.Pump || kind == LabPortKind.Collector) air = connected;
            else if (kind == LabPortKind.Reference || kind == LabPortKind.Interface) reference = connected;
            else signal = connected;
            _workbench.ConfigureConnections(air, reference, signal, session.CorrectPolarity, _workbench.Valves.SelectedOpen, true);
        }

        public void Refresh()
        {
            if (_workbench == null) return;
            if (_kind != _workbench.Session.Definition.Kind)
            {
                _pending = null; Status = _workbench.IsAssessment ? "Выберите разъёмы для сборки схемы" : "Соедините помпу с коллектором, ПДЭ с «Инт», датчик с токовым входом";
            }
            _kind = _workbench.Session.Definition.Kind;
            if (_pending != null && IsConnected(_pending.Kind)) _pending = null;
            foreach (var port in _ports)
            {
                bool available = (!port.Laboratory.HasValue || port.Laboratory.Value == _kind) &&
                    (!_workbench.Session.Definition.Mechanical || port.Kind != LabPortKind.Current && port.Kind != LabPortKind.Sensor);
                port.gameObject.SetActive(available);
                port.RefreshColor();
            }
        }

        private void Update()
        {
            if (_pending != null && Input.GetKeyDown(KeyCode.Escape))
            {
                _pending = null; Status = "Выбор разъёма отменён"; Refresh();
            }
        }

        private static Mesh CreateRing()
        {
            var vertices = new Vector3[48]; var triangles = new int[144];
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI / 12;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                vertices[i * 2] = direction * 0.085f;
                vertices[i * 2 + 1] = direction * 0.103f;
                int next = (i + 1) % 24;
                int n = i * 6;
                triangles[n] = i * 2; triangles[n + 1] = next * 2; triangles[n + 2] = i * 2 + 1;
                triangles[n + 3] = i * 2 + 1; triangles[n + 4] = next * 2; triangles[n + 5] = next * 2 + 1;
            }
            var mesh = new Mesh { name = "Connector status ring" };
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var port in _ports) if (port != null) Destroy(port.gameObject);
            if (_material != null) Destroy(_material);
            if (_ring != null) Destroy(_ring);
        }
    }
}
