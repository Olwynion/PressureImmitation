using UnityEngine;

namespace ThreeD
{
    [ExecuteAlways, DefaultExecutionOrder(200)]
    [RequireComponent(typeof(LineRenderer), typeof(MeshFilter), typeof(MeshRenderer))]
    public class ConnectionTubeVisual : MonoBehaviour
    {
        private LineRenderer _source;
        private Mesh _mesh;
        private Vector3[] _centers, _vertices, _normals;
        private int _count;
        private const int Sides = 10;

        private void OnEnable()
        {
            _source = GetComponent<LineRenderer>();
            _source.enabled = false;
            _mesh = new Mesh { name = "Flexible round tube", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            _count = 0;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = _source.sharedMaterial;
            Rebuild(true);
        }

        private void LateUpdate() { Rebuild(false); }

        private void Rebuild(bool force)
        {
            if (_source == null || _mesh == null || _source.positionCount < 2) return;
            int count = _source.positionCount;
            bool resize = count != _count;
            bool changed = force || resize;
            if (!changed)
                for (int i = 0; i < count; i++)
                    if ((_source.GetPosition(i) - _centers[i]).sqrMagnitude > 0.000001f) { changed = true; break; }
            if (!changed) return;
            if (resize)
            {
                _count = count;
                _centers = new Vector3[count]; _vertices = new Vector3[count * Sides]; _normals = new Vector3[count * Sides];
                _mesh.Clear();
            }
            _source.GetPositions(_centers);
            Vector3 right = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var tangent = (_centers[Mathf.Min(i + 1, count - 1)] - _centers[Mathf.Max(0, i - 1)]).normalized;
                right -= tangent * Vector3.Dot(right, tangent);
                if (right.sqrMagnitude < 0.001f) right = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > 0.95f ? Vector3.forward : Vector3.up);
                right.Normalize();
                var up = Vector3.Cross(right, tangent).normalized;
                float radius = Mathf.Lerp(_source.startWidth, _source.endWidth, i / (float)(count - 1)) * 0.5f;
                for (int side = 0; side < Sides; side++)
                {
                    float angle = side * 2f * Mathf.PI / Sides;
                    var normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    int index = i * Sides + side;
                    _vertices[index] = transform.InverseTransformPoint(_centers[i] + normal * radius);
                    _normals[index] = transform.InverseTransformDirection(normal);
                }
            }
            _mesh.vertices = _vertices; _mesh.normals = _normals;
            if (resize)
            {
                var indices = new int[(count - 1) * Sides * 6]; int index = 0;
                for (int ring = 0; ring < count - 1; ring++)
                    for (int side = 0; side < Sides; side++)
                    {
                        int a = ring * Sides + side, b = ring * Sides + (side + 1) % Sides, c = a + Sides, d = b + Sides;
                        indices[index++] = a; indices[index++] = c; indices[index++] = b;
                        indices[index++] = b; indices[index++] = c; indices[index++] = d;
                    }
                _mesh.triangles = indices;
            }
            _mesh.RecalculateBounds();
        }

        private void OnDisable()
        {
            if (_source != null) _source.enabled = true;
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh);
                _mesh = null;
            }
        }
    }
}
