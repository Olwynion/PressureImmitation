using NUnit.Framework;
using Laboratory;

public class TestVariableSensorNoise
{
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void ReadingsVaryOverTimeWithoutChangingTheUnderlyingPressure(LabKind kind)
    {
        var d=LabDefinition.Get(kind);
        float first=LabFaultModel.Reading(d,LabFault.Healthy,0,false,0);
        float min=first,max=first;
        for(int i=1;i<200;i++)
        {
            float value=LabFaultModel.Reading(d,LabFault.Healthy,0,false,i*.1f);
            min=UnityEngine.Mathf.Min(min,value); max=UnityEngine.Mathf.Max(max,value);
            Assert.Less(UnityEngine.Mathf.Abs(value-first),d.Span*.00025f);
            Assert.AreEqual(value,LabFaultModel.Reading(d,LabFault.Healthy,0,false,i*.1f));
        }
        Assert.Greater(max-min,d.Span*.0001f);
    }
    [TestCase(LabKind.Pressure76)]
    [TestCase(LabKind.Vacuum77)]
    public void HysteresisVariesAcrossTheRangeAndHealthyErrorStaysWithinClass(LabKind kind)
    {
        var d=LabDefinition.Get(kind); float min=float.MaxValue,max=0;
        for(int i=0;i<20;i++)
        {
            float p=d.Lower+d.Span*i/19f;
            float forward=LabFaultModel.Reading(d,LabFault.Healthy,p,false,0);
            float backward=LabFaultModel.Reading(d,LabFault.Healthy,p,true,0);
            float gap=UnityEngine.Mathf.Abs(backward-forward);
            min=UnityEngine.Mathf.Min(min,gap);max=UnityEngine.Mathf.Max(max,gap);
            Assert.Less(UnityEngine.Mathf.Abs(backward-p)/d.Span*100,d.Accuracy);
        }
        Assert.Greater(max-min,d.Span*.0002f);
    }
}
