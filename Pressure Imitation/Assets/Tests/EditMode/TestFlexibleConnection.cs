using NUnit.Framework;
using UnityEngine;
using ThreeD;
using System.Reflection;

public class TestFlexibleConnection
{
    [Test]
    public void MovingInstrument_KeepsBothCableEndsAttached()
    {
        var cable = new GameObject("Cable");
        var a = new GameObject("Instrument port");
        var b = new GameObject("Stand port");
        try
        {
            var connection = cable.AddComponent<FlexibleConnection>();
            typeof(FlexibleConnection).GetField("_anchors", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(connection, new[] { a.transform, b.transform });
            a.transform.position = new Vector3(1, 2, 3); b.transform.position = new Vector3(4, 5, 6);
            connection.Refresh(true);
            var line = cable.GetComponent<LineRenderer>();
            Assert.AreEqual(a.transform.position, line.GetPosition(0));
            Assert.AreEqual(b.transform.position, line.GetPosition(line.positionCount - 1));
            a.transform.position += new Vector3(8, -1, 2);
            connection.Refresh();
            Assert.AreEqual(a.transform.position, line.GetPosition(0));
            Assert.AreEqual(b.transform.position, line.GetPosition(line.positionCount - 1));
        }
        finally { Object.DestroyImmediate(cable); Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
    }
    [Test]
    public void VerticalTurn_StaysInsideWallClearance()
    {
        var cable = new GameObject("Cable");
        var a = new GameObject("Table"); var b = new GameObject("Lower guide"); var c = new GameObject("Upper guide");
        try
        {
            var connection = cable.AddComponent<FlexibleConnection>();
            a.transform.position = new Vector3(-0.5f, 3f, -15f);
            b.transform.position = new Vector3(3.75f, 4.6f, -16.5f);
            c.transform.position = new Vector3(3.75f, 12.8f, -16.5f);
            typeof(FlexibleConnection).GetField("_anchors", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(connection, new[] { a.transform, b.transform, c.transform });
            connection.Refresh(true);
            var line = cable.GetComponent<LineRenderer>();
            for (int i = 0; i < line.positionCount; i++) Assert.LessOrEqual(line.GetPosition(i).x, 3.781f);
        }
        finally { Object.DestroyImmediate(cable); Object.DestroyImmediate(a); Object.DestroyImmediate(b); Object.DestroyImmediate(c); }
    }}
