namespace Laboratory
{
    using UnityEngine;

    public sealed class LabValveBank : MonoBehaviour
    {
        private ValveController[] _branches;
        private float[] _pressures;
        public int SelectedIndex { get; private set; }
        public int Count => _branches == null ? 0 : _branches.Length;
        public bool SelectedOpen => Count > 0 && _branches[SelectedIndex] != null && _branches[SelectedIndex].GetOpennessDegree() > 0.01f;
        public float SelectedPressure => Count > 0 ? _pressures[SelectedIndex] : 0f;
        public float SelectedOpenness => Count > 0 && _branches[SelectedIndex] != null
            ? _branches[SelectedIndex].GetOpennessDegree() : 0f;
        public ValveController Branch(int index) => _branches[index];

        public void InitializeScene()
        {
            var branches = new ValveController[5];
            foreach (var root in FindObjectsOfType<Transform>(true))
            {
                for (int i = 0; i < branches.Length; i++)
                {
                    if (root.name != "Вентиль №" + (i + 1)) continue;
                    foreach (Transform child in root)
                    {
                        if (!child.name.StartsWith("Sphere.")) continue;
                        if (!child.TryGetComponent(out ValveController valve)) valve = child.gameObject.AddComponent<ValveController>();
                        if (!child.TryGetComponent<Collider>(out _) && child.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                        {
                            var collider = child.gameObject.AddComponent<BoxCollider>();
                            collider.center = filter.sharedMesh.bounds.center;
                            collider.size = filter.sharedMesh.bounds.size;
                        }
                        valve.ConfigureLaboratoryBranch(child);
                        ConfigureBranchPicking(child);
                        branches[i] = valve;
                        break;
                    }
                }
            }
            Initialize(branches);
            for (int i = 0; i < Count; i++)
                if (_branches[i] == null) Debug.LogError("Не найден вентиль ветви " + (i + 1));
        }

        public void Initialize(ValveController[] branches)
        {
            _branches = branches;
            _pressures = new float[Count];
        }

        public static void ConfigureBranchPicking(Transform handle)
        {
            int layer = LayerMask.NameToLayer("Interact");
            if (layer >= 0) handle.gameObject.layer = layer;
            foreach (var collider in handle.GetComponents<Collider>())
            {
                collider.enabled = true;
                // Луч взаимодействия не учитывает триггеры: рукоятка должна иметь обычный коллайдер.
                collider.isTrigger = false;
            }
        }

        public void SelectBranch(int index)
        {
            if (index < 0 || index >= Count) throw new System.ArgumentOutOfRangeException(nameof(index));
            SelectedIndex = index;
            for (int i = 0; i < Count; i++)
                if (_branches[i] != null) _branches[i].SetLaboratoryIsolation(i != index);
        }

        public void SetSelectedOpen(bool open)
        {
            if (Count > 0 && _branches[SelectedIndex] != null) _branches[SelectedIndex].SetClosureDegree(open ? 0f : 1f);
        }

        public void ResetPressure()
        {
            for (int i = 0; i < Count; i++) _pressures[i] = 0f;
        }

        public float[] CapturePressures() => (float[])_pressures.Clone();
        public void RestorePressures(float[] values)
        {
            if (values == null || values.Length != Count) throw new System.ArgumentException("Неверное число ветвей");
            for (int i = 0; i < Count; i++)
            {
                if (!LabDefinition.Finite(values[i])) throw new System.ArgumentException("Неверное давление ветви");
                _pressures[i] = values[i];
            }
        }

        public void Observe(float manifoldPressure)
        {
            if (!LabDefinition.Finite(manifoldPressure)) return;
            for (int i = 0; i < Count; i++)
                if (_branches[i] != null && _branches[i].GetOpennessDegree() > 0.01f) _pressures[i] = manifoldPressure;
            // В закрытой ветви сохраняется запертое давление.
        }

        public static int BranchFor(LabKind kind) => kind == LabKind.Manometer75 ? 0 : kind == LabKind.Pressure76 ? 3 : 2;
    }
}
