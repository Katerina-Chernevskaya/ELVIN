using System.Security.Cryptography;
using SkiaSharp;
using Xunit;

namespace Elvin.Core.Tests;

public class BrandingTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "assets", "branding");
    private static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];

    [Fact]
    public void ApprovedIconContainsAllTenResolutions()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "elvin.ico"));
        Assert.Equal("90C7AD591DB779E31D826FF22AAE8678F569ADA68715A3DBF1FAE707B99C8663",
            Convert.ToHexString(SHA256.HashData(bytes)));
        Assert.Equal(0x10000, BitConverter.ToInt32(bytes, 0));
        Assert.Equal(Sizes.Length, BitConverter.ToUInt16(bytes, 4));
        for (int index = 0; index < Sizes.Length; index++)
        {
            int entry = 6 + index * 16;
            Assert.Equal(Sizes[index] % 256, bytes[entry]);
            Assert.Equal(bytes[entry], bytes[entry + 1]);
            int offset = BitConverter.ToInt32(bytes, entry + 12);
            Assert.InRange(BitConverter.ToInt32(bytes, entry + 8), 1, bytes.Length - offset);
        }
    }

    [Fact]
    public void ApprovedMasterAndExportsHaveVisibleArtAndTransparentBackgrounds()
    {
        Assert.Contains("Version: 7A-preview-v1", File.ReadAllText(Path.Combine(Root, "README.md")));
        foreach (int size in Sizes.Append(512).Append(1254))
        {
            string path = size == 1254 ? "elvin-master.png" : $"png/elvin-{size}.png";
            using var image = SKBitmap.Decode(Path.Combine(Root, path));
            Assert.Equal((size, size), (image.Width, image.Height));
            Assert.Equal(0, image.GetPixel(0, 0).Alpha);
            Assert.True(image.GetPixel(size / 2, size / 2).Alpha > 128);
        }
        using var preview = SKBitmap.Decode(Path.Combine(Root, "size-preview.png"));
        Assert.Equal((960, 320), (preview.Width, preview.Height));
    }
}
