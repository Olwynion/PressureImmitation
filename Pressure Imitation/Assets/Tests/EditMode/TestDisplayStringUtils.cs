using IKCSU260.Display;
using NUnit.Framework;

public class TestDisplayStringUtils
{
    [Test]
    public void Clean_NullText_ReturnsEmpty()
    {
        Assert.AreEqual("", DisplayStringUtils.Clean(null));
    }

    [Test]
    public void Clean_EmptyText_ReturnsEmpty()
    {
        Assert.AreEqual("", DisplayStringUtils.Clean(""));
    }

    [Test]
    public void Clean_NormalText_Unchanged()
    {
        Assert.AreEqual("hello", DisplayStringUtils.Clean("hello"));
    }

    [Test]
    public void Clean_WindowsLineEndings_Converted()
    {
        Assert.AreEqual("a\nb", DisplayStringUtils.Clean("a\r\nb"));
    }

    [Test]
    public void Clean_MacLineEndings_Converted()
    {
        Assert.AreEqual("a\nb", DisplayStringUtils.Clean("a\rb"));
    }

    [Test]
    public void Clean_MixedLineEndings_AllConverted()
    {
        Assert.AreEqual("a\nb\nc", DisplayStringUtils.Clean("a\r\nb\rc"));
    }

    [Test]
    public void FormatMeasurement_NullText_ReturnsEmpty()
    {
        Assert.AreEqual("", DisplayStringUtils.FormatMeasurement(null));
    }

    [Test]
    public void FormatMeasurement_SingleLine_ReturnsSame()
    {
        Assert.AreEqual("test", DisplayStringUtils.FormatMeasurement("test"));
    }

    [Test]
    public void FormatMeasurement_MultiLine_Joins()
    {
        string result = DisplayStringUtils.FormatMeasurement("a\nb");
        Assert.AreEqual("a\nb", result);
    }

    [Test]
    public void FormatMeasurement_TrailingNewline_Trimmed()
    {
        string result = DisplayStringUtils.FormatMeasurement("a\nb\n");
        Assert.AreEqual("a\nb", result);
    }
}
