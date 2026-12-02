using System.Text;
using Litty.Core.Services;

namespace Litty.Tests;

public class ZmodemDetectorTests
{
    [Fact]
    public void Detects_hex_zrqinit_as_receive()
    {
        var bytes = new byte[] { 0x2a, 0x2a, 0x18, (byte)'B', (byte)'0', (byte)'0', 0x30 };
        Assert.Equal(ZmodemDetection.ReceiveOffer, ZmodemDetector.Detect(bytes));
    }

    [Fact]
    public void Detects_hex_zrinit_as_send()
    {
        var bytes = new byte[] { 0x2a, 0x2a, 0x18, (byte)'B', (byte)'0', (byte)'1', 0x30 };
        Assert.Equal(ZmodemDetection.SendOffer, ZmodemDetector.Detect(bytes));
    }

    [Fact]
    public void Detects_lrzsz_text_cues()
    {
        Assert.Equal(
            ZmodemDetection.SendOffer,
            ZmodemDetector.Detect(Encoding.ASCII.GetBytes("rz waiting to receive.")));
        Assert.Equal(
            ZmodemDetection.ReceiveOffer,
            ZmodemDetector.Detect(Encoding.ASCII.GetBytes("foo **B00 bar")));
        Assert.Equal(ZmodemDetection.None, ZmodemDetector.Detect(Encoding.ASCII.GetBytes("hello")));
    }
}
