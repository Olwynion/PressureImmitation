using NUnit.Framework;
using UnityEngine;
using System.Reflection;
using ThreeD;

public class TestInstrumentInspection
{
    [TestCase(true)]
    [TestCase(false)]
    public void Inspection_RestoresCameraAndPriorControllerState(bool initiallyEnabled)
    {
        var go = new GameObject("Inspection test");
        var cameraObject = new GameObject("Camera");
        var target = new GameObject("Target");
        float oldTime = Time.timeScale;
        var oldLock = Cursor.lockState;
        bool oldVisible = Cursor.visible;
        try
        {
            Time.timeScale = 1f;
            go.transform.localScale = new Vector3(2f, 7f, 2f);
            cameraObject.transform.SetParent(go.transform, false);
            cameraObject.transform.localPosition = new Vector3(0.2f, 0.9f, -0.1f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.3f;
            var player = go.AddComponent<PlayerController>();
            var interaction = go.AddComponent<InteractionSystem>();
            player.enabled = interaction.enabled = initiallyEnabled;
            var inspection = go.AddComponent<InstrumentInspection>();
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(InstrumentInspection).GetField("_camera", flags).SetValue(inspection, camera);
            typeof(InstrumentInspection).GetField("_player", flags).SetValue(inspection, player);
            typeof(InstrumentInspection).GetField("_interaction", flags).SetValue(inspection, interaction);
            var original = camera.transform.localPosition;
            inspection.BeginInspection(new InstrumentInspection.Target { Root = target.transform });
            Assert.IsTrue(inspection.IsInspecting);
            Assert.IsFalse(player.enabled);
            typeof(InstrumentInspection).GetMethod("LateUpdate", flags).Invoke(inspection, null);
            inspection.EndInspection();
            Assert.IsFalse(inspection.IsInspecting);
            Assert.AreEqual(original, camera.transform.localPosition);
            Assert.AreEqual(55f, camera.fieldOfView);
            Assert.AreEqual(0.3f, camera.nearClipPlane);
            Assert.AreEqual(initiallyEnabled, player.enabled);
            Assert.AreEqual(initiallyEnabled, interaction.enabled);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(target);
            Time.timeScale = oldTime;
            Cursor.lockState = oldLock;
            Cursor.visible = oldVisible;
        }
    }
}
