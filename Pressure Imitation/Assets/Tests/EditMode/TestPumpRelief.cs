namespace Laboratory.Tests
{
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestPumpRelief
    {
        [Test]
        public void ReliefTargetsItsActualValveAndCanBeSelectedThroughOnlyItsOwnPumpCollider()
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var systemObject = new GameObject("Interaction");
            GameObject blocker = null;
            try
            {
                var pump = root.AddComponent<PumpController>();
                typeof(PumpController).GetField("blocksOtherInteraction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(pump, true);
                var system = systemObject.AddComponent<InteractionSystem>();
                var actualValve = new GameObject("Actual relief"); actualValve.transform.SetParent(root.transform);
                var valve = actualValve.AddComponent<ValveController>(); valve.SetClosureDegree(1);
                var head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                head.transform.SetParent(root.transform); head.transform.localPosition = new Vector3(0, 0, .2f);
                head.transform.localScale = Vector3.one * .2f;
                var control = head.AddComponent<ThreeD.PumpReliefControl>();
                control.Initialize(pump, valve, system, null);
                control.AdjustOpening(.5f); Assert.AreEqual(.5f, valve.GetOpennessDegree(), .0001f);
                Physics.SyncTransforms();
                var ray = new Ray(new Vector3(0, 0, -2), Vector3.forward);
                Assert.AreSame(control, system.ResolveInteractionTarget(ray));
                blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blocker.transform.position = new Vector3(0, 0, -1);
                blocker.transform.localScale = new Vector3(.5f, .5f, .1f);
                Physics.SyncTransforms();
                Assert.IsNull(system.ResolveInteractionTarget(ray), "Посторонний предмет перекрывает выбор клапана");
                pump.Interact(null); system.StartCurrentAction(pump);
                system.ActivateTarget(control, control.GetInteractionKey()); Assert.IsTrue(control.IsActive);
                Assert.IsTrue(pump.IsActive, "Выбор клапана не кладёт помпу на стол");
                system.ActivateTarget(control, control.GetInteractionKey()); Assert.IsFalse(control.IsActive);
                Assert.IsTrue(pump.IsActive);
            }
            finally
            {
                Object.DestroyImmediate(root); Object.DestroyImmediate(systemObject);
                if (blocker != null) Object.DestroyImmediate(blocker);
            }
        }
    }
}
