namespace Laboratory.Tests
{
    using System.Collections.Generic;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;

    public sealed class TestConnectionPointerPicking
    {
        private GameObject _root, _portObject, _blocker;
        private LabConnectionPorts _ports;
        private LabConnectionPort _port;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Connection test");
            _ports = _root.AddComponent<LabConnectionPorts>();
            _portObject = new GameObject("Socket", typeof(SphereCollider), typeof(MeshRenderer));
            _portObject.transform.position = new Vector3(.13f, 0, 3f);
            _portObject.GetComponent<SphereCollider>().radius = .035f;
            _port = _portObject.AddComponent<LabConnectionPort>();
            _port.Initialize(_ports, LabPortKind.Collector, "Коллектор", null, _portObject.GetComponent<Renderer>());
            var list = (List<LabConnectionPort>)typeof(LabConnectionPorts).GetField("_ports", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_ports);
            list.Add(_port);
            _root.AddComponent<InteractionSystem>().RegisterConnectionPorts(_ports);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (_blocker != null) Object.DestroyImmediate(_blocker);
            Object.DestroyImmediate(_portObject);
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void SlightAimErrorStillSelectsSocket()
        {
            var ray = new Ray(Vector3.zero, Vector3.forward);
            Assert.IsFalse(Physics.Raycast(ray, out _, 5.5f));
            Assert.AreSame(_port, _root.GetComponent<InteractionSystem>().ResolveInteractionTarget(ray));
        }

        [Test]
        public void AnnotationDoesNotNeedAPhysicalColliderForPicking()
        {
            _portObject.GetComponent<SphereCollider>().enabled = false;
            Physics.SyncTransforms();
            Assert.AreSame(_port, _root.GetComponent<InteractionSystem>().ResolveInteractionTarget(
                new Ray(Vector3.zero, _portObject.transform.position.normalized)));
        }

        [Test]
        public void SocketCannotBeSelectedThroughOpaqueObject()
        {
            _blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _blocker.transform.position = new Vector3(.065f, 0, 1.5f);
            _blocker.transform.localScale = new Vector3(.6f, .6f, .1f);
            Physics.SyncTransforms();
            Assert.IsNull(_root.GetComponent<InteractionSystem>().ResolveInteractionTarget(new Ray(Vector3.zero, Vector3.forward)));
            Assert.IsFalse(_port.CanBeSeenFrom(Vector3.zero));
        }

        [Test]
        public void DistantOrInactiveSocketsCannotBeSelected()
        {
            _portObject.transform.position = Vector3.forward * 6;
            Physics.SyncTransforms();
            Assert.IsNull(_ports.ResolvePort(new Ray(Vector3.zero, Vector3.forward), 5.5f));
            _portObject.transform.position = Vector3.forward * 2;
            _portObject.SetActive(false);
            Physics.SyncTransforms();
            Assert.IsNull(_ports.ResolvePort(new Ray(Vector3.zero, Vector3.forward), 5.5f));
        }

        [Test]
        public void InteractionCannotConnectFromAcrossTheRoom()
        {
            _portObject.transform.position = Vector3.forward * (LabConnectionPorts.InteractionDistance + 1f);
            Physics.SyncTransforms();
            Assert.IsNull(_root.GetComponent<InteractionSystem>().ResolveInteractionTarget(new Ray(Vector3.zero, Vector3.forward)));
        }

        [Test]
        public void CancellingConnectionConsumesEscapeForTheWholeFrame()
        {
            _ports.Activate(_port);
            Assert.AreSame(_port, _ports.Pending);
            Assert.IsTrue(_ports.CancelSelection());
            Assert.IsNull(_ports.Pending);
            Assert.IsTrue(_root.GetComponent<InteractionSystem>().TryCancelConnectionSelection());
            Assert.IsFalse(_ports.CancelSelection());
        }

        [Test]
        public void NearbyReliefHandleDoesNotStealSocketAim()
        {
            _blocker = new GameObject("Pump", typeof(PumpController));
            var pump = _blocker.GetComponent<PumpController>();
            _portObject.transform.SetParent(_blocker.transform, true);
            _portObject.transform.position = new Vector3(.1f, 0, 3f);
            _port.Initialize(_ports, LabPortKind.Pump, "Помпа", null, _portObject.GetComponent<Renderer>());
            var handle = new GameObject("Relief", typeof(SphereCollider), typeof(ThreeD.PumpReliefControl));
            handle.transform.SetParent(_blocker.transform, false);
            handle.transform.position = Vector3.forward * 3f;
            handle.GetComponent<SphereCollider>().radius = .25f;
            var relief = handle.GetComponent<ThreeD.PumpReliefControl>();
            typeof(ThreeD.PumpReliefControl).GetProperty("Pump").SetValue(relief, pump);
            var interaction = _root.GetComponent<InteractionSystem>();
            interaction.RegisterPumpRelief(relief);
            Physics.SyncTransforms();
            Assert.AreSame(_port, interaction.ResolveInteractionTarget(new Ray(Vector3.zero, _portObject.transform.position.normalized)));
            Assert.AreSame(relief, interaction.ResolveInteractionTarget(new Ray(Vector3.zero, Vector3.forward)));
        }

        [Test]
        public void NearbyWrongSocketDoesNotOverrideBetterAlignedSocket()
        {
            _blocker = new GameObject("Second socket", typeof(SphereCollider), typeof(MeshRenderer));
            _blocker.transform.position = new Vector3(.02f, 0, 3f);
            _blocker.GetComponent<SphereCollider>().radius = .035f;
            var closer = _blocker.AddComponent<LabConnectionPort>();
            closer.Initialize(_ports, LabPortKind.Interface, "Инт", null, _blocker.GetComponent<Renderer>());
            var list = (List<LabConnectionPort>)typeof(LabConnectionPorts).GetField("_ports", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_ports);
            list.Add(closer);
            Physics.SyncTransforms();
            Assert.AreSame(closer, _ports.ResolvePort(new Ray(Vector3.zero, Vector3.forward), 5.5f));
        }
    }
}
