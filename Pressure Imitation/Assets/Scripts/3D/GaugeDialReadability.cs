namespace ThreeD
{
    using System.Collections.Generic;
    using TMPro;
    using UnityEngine;

    public sealed class GaugeDialReadability : MonoBehaviour
    {
        private Mesh _ticks, _dial, _hub;
        private Material _paper, _needleInk;

        private void Start()
        {
            var ticks = transform.Find("Scale ticks");
            if (ticks == null) return;
            _ticks = BuildTicks();
            ticks.GetComponent<MeshFilter>().sharedMesh = _ticks;
            // Меняется только печать на существующем циферблате, корпус и обод сохраняются.
            _paper = new Material(Shader.Find("Unlit/Color")) { color = new Color32(246, 245, 235, 255) };
            var face = new GameObject("Matte dial print", typeof(MeshFilter), typeof(MeshRenderer));
            face.transform.SetParent(transform, false); face.transform.localPosition = new Vector3(0, 0, 0.003f);
            _dial = BuildDial(); face.GetComponent<MeshFilter>().sharedMesh = _dial;
            face.GetComponent<MeshRenderer>().sharedMaterial = _paper;
            var hub = new GameObject("Needle hub", typeof(MeshFilter), typeof(MeshRenderer));
            hub.transform.SetParent(transform, false); hub.transform.localPosition = new Vector3(0, 0, -0.016f);
            _hub = BuildDial(0.035f); hub.GetComponent<MeshFilter>().sharedMesh = _hub;
            hub.GetComponent<MeshRenderer>().sharedMaterial = ticks.GetComponent<MeshRenderer>().sharedMaterial;
            foreach (var label in GetComponentsInChildren<TextMeshPro>())
            {
                label.color = new Color32(21, 27, 31, 255);
                if (label.name.StartsWith("Scale ") && label.name != "Scale label")
                {
                    label.fontSize = 0.92f;
                    label.fontStyle = FontStyles.Bold;
                    label.rectTransform.sizeDelta = new Vector2(0.17f, 0.15f);
                    label.enableWordWrapping = false;
                }
                if (label.name == "Pressure unit")
                {
                    label.fontSize = 0.64f;
                    label.rectTransform.sizeDelta = new Vector2(0.52f, 0.13f);
                }
            }
            var needle = transform.Find("Pressure needle").GetComponent<LineRenderer>();
            _needleInk = new Material(Shader.Find("Unlit/Color")) { color = new Color32(174, 35, 30, 255) };
            needle.sharedMaterial = _needleInk;
            needle.startWidth = 0.018f; needle.endWidth = 0.004f;
        }

        private static Mesh BuildTicks()
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int i = 0; i <= 60; i++)
            {
                float angle = (225f - i * 4.5f) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                float width = i % 10 == 0 ? 0.007f : i % 5 == 0 ? 0.005f : 0.003f;
                float inner = i % 10 == 0 ? 0.355f : i % 5 == 0 ? 0.37f : 0.397f;
                var side = new Vector3(-direction.y, direction.x, 0) * width;
                int n = vertices.Count;
                vertices.Add(direction * inner - side); vertices.Add(direction * inner + side);
                vertices.Add(direction * 0.44f + side); vertices.Add(direction * 0.44f - side);
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var mesh = new Mesh { name = "Readable 0–6 scale · division 0.1" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); return mesh;
        }

        private static Mesh BuildDial(float radius = 0.47f)
        {
            var vertices = new Vector3[97]; var triangles = new int[288];
            for (int i = 0; i < 96; i++)
            {
                float angle = i * Mathf.PI / 48;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                triangles[i * 3] = 0; triangles[i * 3 + 1] = (i + 1) % 96 + 1; triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "Matte dial surface" };
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals(); return mesh;
        }

        private void OnDestroy()
        {
            if (_ticks != null) Destroy(_ticks);
            if (_dial != null) Destroy(_dial);
            if (_hub != null) Destroy(_hub);
            if (_paper != null) Destroy(_paper);
            if (_needleInk != null) Destroy(_needleInk);
        }
    }
}
