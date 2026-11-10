using NUnit.Framework;
using UnityEngine;

public class TestHeldInstrumentFraming
{
    [TestCase(0.5625f)]
    [TestCase(1f)]
    [TestCase(1.777778f)]
    [TestCase(2.333333f)]
    public void CompleteInstrument_FitsViewportAtDifferentAspects(float aspect)
    {
        var bounds = new Bounds(new Vector3(0, 3.7f, 0), new Vector3(1.4f, 7.4f, 3.6f));
        var scale = Vector3.one * 0.36f;
        var rotation = Quaternion.Euler(0, 270, 0);
        float distance = IKSU_260.RequiredHoldDistance(bounds, scale, rotation, 55f, aspect);
        float tangent = Mathf.Tan(55f * Mathf.Deg2Rad * 0.5f);
        for (int i = 0; i < 8; i++)
        {
            var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            var p = rotation * Vector3.Scale(Vector3.Scale(bounds.extents, sign), scale) + Vector3.forward * distance;
            Assert.Greater(p.z, 0f);
            Assert.LessOrEqual(Mathf.Abs(p.x / (p.z * tangent * aspect)), 0.841f);
            Assert.LessOrEqual(Mathf.Abs(p.y / (p.z * tangent)), 0.841f);
        }
    }
}
