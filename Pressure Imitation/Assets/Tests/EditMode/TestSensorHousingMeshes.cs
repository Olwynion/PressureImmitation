namespace Laboratory.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;

    public sealed class TestSensorHousingMeshes
    {
        [Test]
        public void StandUsesNativeFbxInsteadOfTemporaryRepairGeometry()
        {
            var dependencies = AssetDatabase.GetDependencies("Assets/Scenes/3D Scene.unity", true);
            CollectionAssert.Contains(dependencies, "Assets/3D models/SensorHousings.fbx");
            Assert.IsFalse(dependencies.Any(path => path.StartsWith("Assets/3D models/Repaired/")));
        }

        [TestCase("Assets/3D models/VisualEnhanced/Converted/Стенд_Основа.asset", "PD2_Housing")]
        [TestCase("Assets/3D models/VisualEnhanced/Converted/Стенд_Основа.001.asset", "PD3_Housing")]
        public void NativeBlenderHousingPreservesOriginalShapeAndHasValidSurface(string referencePath, string nativeName)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath("Assets/3D models/SensorHousings.fbx").OfType<Mesh>().Single(m => m.name == nativeName);
            var reference = AssetDatabase.LoadAssetAtPath<Mesh>(referencePath);
            Assert.IsNotNull(mesh); Assert.IsNotNull(reference);
            Assert.Greater(mesh.triangles.Length, reference.triangles.Length);
            Assert.Less((mesh.bounds.min - reference.bounds.min).magnitude, .0000002f);
            Assert.Less((mesh.bounds.max - reference.bounds.max).magnitude, .0000002f);
            var repairedVertices = mesh.vertices;
            foreach (var original in reference.vertices)
                Assert.IsTrue(repairedVertices.Any(v => (v - original).sqrMagnitude < .00000000000001f),
                    "Original vertices must remain in place");
            Assert.IsTrue(mesh.normals.All(n => n.sqrMagnitude > .99f), "Exported normals must remain valid at the repaired area");
            float epsilon = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z) * .00001f;
            var welded = new Dictionary<Vector3Int, int>();
            var ids = new int[mesh.vertexCount];
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i] / epsilon;
                var key = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
                if (!welded.TryGetValue(key, out int index)) { index = welded.Count; welded.Add(key, index); }
                ids[i] = index;
            }
            var edges = new Dictionary<long, int>();
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = ids[triangles[i]], b = ids[triangles[i + 1]], c = ids[triangles[i + 2]];
                if (a == b || b == c || c == a) continue;
                Add(a, b); Add(b, c); Add(c, a);
            }
            void Add(int a, int b)
            {
                long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                edges.TryGetValue(key, out int count); edges[key] = count + 1;
            }
            Assert.IsTrue(edges.Values.All(count => count == 2), "Housing must be closed and manifold");
        }
    }
}
