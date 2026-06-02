using NUnit.Framework;

public class TestDeviceSettings
{
    private IKCSU260.Menu.MenuSystem.DeviceSettings _ds;

    [SetUp]
    public void Setup()
    {
        _ds = new IKCSU260.Menu.MenuSystem.DeviceSettings();
    }

    [Test]
    public void DefaultValues_AreCorrect()
    {
        Assert.AreEqual(10, _ds.averaging);
        Assert.AreEqual(3, _ds.precision);
        Assert.IsFalse(_ds.relayTest);
        Assert.IsTrue(_ds.soundEnabled);
        Assert.AreEqual(100, _ds.contrast);
        Assert.IsTrue(_ds.autoOff);
        Assert.AreEqual(System.TimeSpan.Zero, _ds.timeOffset);
    }
}
