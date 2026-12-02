namespace Laboratory.Tests
{
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestManometerGaze
    {
        [Test]
        public void ReadingRequiresDirectUnobstructedLookAtDial()
        {
            var eye = new GameObject("Eye"); var face = new GameObject("Dial"); GameObject blocker = null;
            try
            {
                var camera = eye.AddComponent<Camera>(); eye.transform.position = Vector3.back * 3;
                Physics.SyncTransforms(); Assert.IsTrue(ThreeD.ManometerGaze.IsLookingAtDial(camera, face.transform));
                eye.transform.rotation = Quaternion.LookRotation(Vector3.right);
                Assert.IsFalse(ThreeD.ManometerGaze.IsLookingAtDial(camera, face.transform));
                eye.transform.rotation = Quaternion.identity;
                blocker = GameObject.CreatePrimitive(PrimitiveType.Cube); blocker.transform.position = Vector3.back * 1.5f;
                Physics.SyncTransforms(); Assert.IsFalse(ThreeD.ManometerGaze.IsLookingAtDial(camera, face.transform));
                Object.DestroyImmediate(blocker); blocker = null;
                eye.transform.position = Vector3.right * 1.5f + Vector3.back * 3; Physics.SyncTransforms();
                Assert.IsFalse(ThreeD.ManometerGaze.IsLookingAtDial(camera, face.transform));
                eye.transform.position = Vector3.forward * 3; eye.transform.rotation = Quaternion.LookRotation(Vector3.back);
                Assert.IsFalse(ThreeD.ManometerGaze.IsLookingAtDial(camera, face.transform));
            }
            finally { if (blocker != null) Object.DestroyImmediate(blocker); Object.DestroyImmediate(eye); Object.DestroyImmediate(face); }
        }
    }
}
