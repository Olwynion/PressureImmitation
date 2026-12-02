namespace Laboratory.Tests
{
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestValvePointerPicking
    {
        [Test]
        public void TriggerHandleBecomesPickableWithoutChangingItsShape()
        {
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cube); var system = new GameObject("Interaction");
            try
            {
                handle.transform.position = Vector3.forward * 2;
                var collider = handle.GetComponent<BoxCollider>(); collider.isTrigger = true;
                var valve = handle.AddComponent<ValveController>(); valve.ConfigureLaboratoryBranch(handle.transform);
                var interaction = system.AddComponent<InteractionSystem>(); Physics.SyncTransforms();
                Assert.IsNull(interaction.ResolveInteractionTarget(new Ray(Vector3.zero, Vector3.forward)));
                var size = collider.size; LabValveBank.ConfigureBranchPicking(handle.transform); Physics.SyncTransforms();
                Assert.IsFalse(collider.isTrigger); Assert.IsTrue(collider.enabled); Assert.AreEqual(size, collider.size);
                Assert.AreSame(valve, interaction.ResolveInteractionTarget(new Ray(Vector3.zero, Vector3.forward)));
            }
            finally { Object.DestroyImmediate(handle); Object.DestroyImmediate(system); }
        }
    }
}
