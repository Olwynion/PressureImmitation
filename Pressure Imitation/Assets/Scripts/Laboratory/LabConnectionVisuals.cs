namespace Laboratory
{
    using System.Collections.Generic;
    using ThreeD;
    using UnityEngine;

    public sealed class LabConnectionVisuals : MonoBehaviour
    {
        private FlexibleConnection _signal;
        private Transform[] _originalSignalAnchors;
        private Transform[] _vacuumSignalAnchors;
        private GameObject _referenceCable, _vacuumPort, _referenceSensor;
        private Transform _referenceGuide, _referenceInput, _referenceSource;
        private readonly List<Object> _owned = new List<Object>();

        public LabConnectionPorts InstallPorts(LabWorkbench workbench, FlexibleConnection hose)
        {
            if (_signal == null || hose == null || _referenceSource == null || _referenceInput == null) return null;
            var ports = gameObject.AddComponent<LabConnectionPorts>();
            ports.Initialize(workbench, hose, _signal, _referenceSource, _referenceInput,
                _vacuumSignalAnchors[_vacuumSignalAnchors.Length - 1]);
            return ports;
        }

        public void Initialize(Transform signalRoot, PressureReadout[] readouts)
        {
            if (signalRoot == null || !signalRoot.TryGetComponent(out _signal)) return;
            _originalSignalAnchors = _signal.GetAnchors();
            RouteCurrentCableOutsideCase();
            var all = Resources.FindObjectsOfTypeAll<Transform>();
            Transform pumpOutlet = null, iksuInput = null;
            foreach (var t in all)
            {
                if (!t.gameObject.scene.IsValid()) continue;
                if (t.name == "Pump pressure outlet") pumpOutlet = t;
                if (t.name == "IKSU current input") iksuInput = t;
            }
            if (pumpOutlet != null && iksuInput != null) CreateReference(pumpOutlet, iksuInput);
            foreach (var readout in readouts)
                if (readout.name == "PD3 Details") CreateVacuumPort(readout.DisplayTransform);
        }

        private void RouteCurrentCableOutsideCase()
        {
            var input = _originalSignalAnchors[0];
            var body = input.parent;
            var exit = body.InverseTransformPoint(_originalSignalAnchors[1].position);
            float side = body.InverseTransformPoint(input.position).z + 2.3f;
            var upper = Anchor("IKSU signal outside upper corner", body,
                body.TransformPoint(new Vector3(exit.x, 4f, side)));
            var lower = Anchor("IKSU signal outside lower corner", body,
                body.TransformPoint(new Vector3(exit.x, -0.6f, side - 0.5f)));
            var route = new List<Transform>(_originalSignalAnchors);
            route.Insert(2, upper); route.Insert(3, lower);
            _originalSignalAnchors = route.ToArray();
            _signal.SetAnchors(_originalSignalAnchors);
        }

        public void Apply(LabSession session)
        {
            if (_signal != null)
            {
                bool vacuum = session.Definition.Kind == LabKind.Vacuum77;
                _signal.SetAnchors(vacuum && _vacuumSignalAnchors != null ? _vacuumSignalAnchors : _originalSignalAnchors);
                if (_vacuumPort != null) _vacuumPort.SetActive(vacuum);
            }
            if (_referenceCable != null) _referenceCable.SetActive(session.ReferenceConnected);
            if (_referenceSensor != null)
            {
                var label = _referenceSensor.GetComponentInChildren<TMPro.TextMeshPro>();
                if (label != null) label.text = session.Definition.Kind == LabKind.Vacuum77 ? "ПДЭ · ДИВ" : "ПДЭ · ДИ";
            }
        }

        private Transform Anchor(string name, Transform parent, Vector3 world)
        {
            var go = new GameObject(name); _owned.Add(go);
            go.transform.SetParent(parent, true); go.transform.position = world;
            return go.transform;
        }

        private Material Material(Color color)
        {
            var material = new Material(Shader.Find("Standard")); material.color = color; _owned.Add(material); return material;
        }

        private GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type); _owned.Add(go); go.name = name;
            go.transform.SetParent(parent, true); go.transform.position = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        private void CreateVacuumPort(Transform display)
        {
            // Сохраняем прежний коридор перед стойкой, меняем только ветвь к выбранному прибору.
            var center = display.position;
            var port = center + display.forward * 0.74f + display.up * 0.36f + display.right * 0.75f;
            _vacuumPort = Part("АИР-20 electrical connector", PrimitiveType.Cylinder, display.parent, port,
                new Vector3(0.16f, 0.09f, 0.16f), Material(new Color32(48, 50, 51, 255)));
            _vacuumPort.transform.rotation = Quaternion.Euler(90, 0, 0);
            var originalEnd = _originalSignalAnchors[_originalSignalAnchors.Length - 1].position;
            var anchors = new Transform[_originalSignalAnchors.Length];
            float deltaZ = port.z - originalEnd.z;
            for (int i = 0; i < anchors.Length; i++)
            {
                var original = _originalSignalAnchors[i];
                if (original.name.StartsWith("PD4"))
                {
                    var p = original.position + Vector3.forward * deltaZ;
                    if (original.name.Contains("DIN") || original.name.Contains("strain")) p.y += port.y - originalEnd.y;
                    anchors[i] = Anchor("7.7 " + original.name, transform, p);
                }
                else anchors[i] = original;
            }
            anchors[anchors.Length - 1] = Anchor("АИР-20 signal endpoint", _vacuumPort.transform, port);
            _vacuumSignalAnchors = anchors;
        }

        private void CreateReference(Transform pumpOutlet, Transform iksuInput)
        {
            var metal = Material(new Color32(142, 151, 154, 255));
            // Боковой штуцер — шланг, торцевой — эталон. Отдельный цилиндр оставляем небольшим клапаном.
            var relief = Part("Pump compact bleed valve", PrimitiveType.Cylinder, pumpOutlet,
                pumpOutlet.position + pumpOutlet.parent.up * 0.14f, new Vector3(0.24f, 0.07f, 0.24f),
                Material(new Color32(223, 153, 38, 255)));
            relief.transform.rotation = Quaternion.FromToRotation(Vector3.up, pumpOutlet.parent.up);
            var target = relief.AddComponent<SphereCollider>(); target.radius = 0.75f;
            var pump = pumpOutlet.GetComponentInParent<PumpController>();
            var pressure = FindObjectOfType<PressureController>();
            var control = relief.AddComponent<PumpReliefControl>();
            control.Initialize(pump, pressure.ReliefValve, FindObjectOfType<InteractionSystem>(), FindObjectOfType<PlayerController>());
            var end = pumpOutlet.parent.Find("Cylinder.048");
            var previous = pumpOutlet.parent.Find("Cylinder.047");
            if (end == null || previous == null || !end.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh == null)
                throw new System.InvalidOperationException("Не найден торцевой штуцер помпы");
            var axis = (end.position - previous.position).normalized;
            var bounds = mesh.sharedMesh.bounds;
            var center = end.TransformPoint(bounds.center);
            float reach = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                reach = Mathf.Max(reach, Vector3.Dot(end.TransformPoint(corner) - center, axis));
            }
            var attachment = Anchor("Pump reference pressure outlet", pumpOutlet.parent, center + axis * reach);
            var stem = Part("ПДЭ pneumatic stem", PrimitiveType.Cylinder, attachment,
                attachment.position + axis * 0.055f, new Vector3(0.10f, 0.055f, 0.10f), metal);
            stem.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            _referenceSensor = Part("ПДЭ-010 reference sensor", PrimitiveType.Cylinder, attachment,
                attachment.position + axis * 0.155f, new Vector3(0.12f, 0.055f, 0.12f), metal);
            _referenceSensor.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            var source = Anchor("ПДЭ digital output", attachment, attachment.position + axis * 0.21f);
            var exit = Anchor("ПДЭ cable exit", attachment, source.position + axis * 0.20f);
            var direction = (_originalSignalAnchors[1].position - _originalSignalAnchors[0].position).normalized;
            // Привязываем интерфейс к существующему крайнему гнезду, а не к смещению в мировых координатах.
            // Так штекер остаётся на корпусе при переносе ИКСУ в руку.
            var interfaceSocket = iksuInput.parent.Find("Cylinder.042");
            var inputPoint = interfaceSocket != null ? interfaceSocket.position + direction * 0.15f :
                iksuInput.position - iksuInput.parent.forward * 0.85f;
            var input = Anchor("IKSU reference input", iksuInput.parent, inputPoint);
            var inputExit = Anchor("IKSU reference cable exit", input, input.position + direction * 0.35f);
            var guide = Anchor("Reference cable free loop", transform, Vector3.Lerp(input.position, source.position, 0.5f) + Vector3.left * 0.5f);
            _referenceGuide = guide; _referenceInput = input; _referenceSource = source;
            var port = Part("IKSU reference connector", PrimitiveType.Cylinder, input, input.position,
                new Vector3(0.12f, 0.10f, 0.12f), metal);
            port.transform.rotation = Quaternion.FromToRotation(Vector3.up, direction);
            _referenceCable = new GameObject("ПДЭ to ИКСУ interface cable", typeof(LineRenderer)); _owned.Add(_referenceCable);
            var line = _referenceCable.GetComponent<LineRenderer>(); line.startWidth = line.endWidth = 0.045f;
            line.sharedMaterial = Material(new Color32(24, 27, 29, 255)); line.useWorldSpace = true;
            var connection = _referenceCable.AddComponent<FlexibleConnection>();
            connection.SetAnchors(new[] { input, inputExit, guide, exit, source });
            _referenceCable.AddComponent<ConnectionTubeVisual>();
        }

        private void LateUpdate()
        {
            if (_referenceGuide != null && _referenceInput != null && _referenceSource != null)
                _referenceGuide.position = Vector3.Lerp(_referenceInput.position, _referenceSource.position, 0.5f) + Vector3.left * 0.5f;
        }

        private void OnDestroy()
        {
            foreach (var item in _owned) if (item != null) Destroy(item);
        }
    }
}
