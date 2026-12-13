using BoardX.Models;

namespace BoardX.Tests;

public class AttachmentTypesTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0];
    private static readonly byte[] Pdf = "%PDF-1.7 body"u8.ToArray();
    private static readonly byte[] Zip = [0x50, 0x4B, 3, 4, 0, 0];
    private static readonly byte[] Webp = "RIFF\0\0\0\0WEBPVP8 "u8.ToArray();

    [Theory]
    [InlineData("shot.png", "image/png")]
    [InlineData("SHOT.JPG", "image/jpeg")]
    [InlineData("a.jpeg", "image/jpeg")]
    [InlineData("log.log", "text/plain")]
    [InlineData("data.csv", "text/csv")]
    [InlineData("report.pdf", "application/pdf")]
    [InlineData("bundle.zip", "application/zip")]
    public void FromFileName_MapsAllowedExtensions(string name, string type) =>
        Assert.Equal(type, AttachmentTypes.FromFileName(name));

    [Theory]
    [InlineData("page.html")]
    [InlineData("image.svg")]
    [InlineData("run.exe")]
    [InlineData("script.js")]
    [InlineData("noextension")]
    public void FromFileName_RejectsRiskyOrUnknownTypes(string name) =>
        Assert.Null(AttachmentTypes.FromFileName(name));

    [Fact]
    public void Validate_AcceptsMatchingContent()
    {
        Assert.Null(AttachmentTypes.Validate("a.png", Png, out var type));
        Assert.Equal("image/png", type);
        Assert.Null(AttachmentTypes.Validate("a.jpg", Jpeg, out _));
        Assert.Null(AttachmentTypes.Validate("a.pdf", Pdf, out _));
        Assert.Null(AttachmentTypes.Validate("a.zip", Zip, out _));
        Assert.Null(AttachmentTypes.Validate("a.webp", Webp, out _));
        Assert.Null(AttachmentTypes.Validate("a.txt", "hello"u8.ToArray(), out _));
    }

    [Fact]
    public void Validate_RejectsContentThatDoesNotMatchTheExtension()
    {
        Assert.NotNull(AttachmentTypes.Validate("fake.png", "<html>"u8.ToArray(), out _));
        Assert.NotNull(AttachmentTypes.Validate("fake.pdf", Png, out _));
        Assert.NotNull(AttachmentTypes.Validate("fake.txt", [1, 0, 2], out _));
    }

    [Fact]
    public void Validate_RejectsEmptyAndTooLargeFiles()
    {
        Assert.NotNull(AttachmentTypes.Validate("a.txt", [], out _));
        Assert.NotNull(AttachmentTypes.Validate("a.zip", new byte[AttachmentTypes.MaxBytes + 1], out _));
    }

    [Fact]
    public void OnlyRasterImagesAreInline()
    {
        Assert.True(AttachmentTypes.IsImage("image/png"));
        Assert.False(AttachmentTypes.IsImage("image/svg+xml"));
        Assert.False(AttachmentTypes.IsImage("application/pdf"));
        Assert.False(AttachmentTypes.IsImage("text/html"));
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("C:\\Users\\x\\shot.png", "shot.png")]
    [InlineData("a\r\nb.png", "ab.png")]
    [InlineData("", "file")]
    public void SafeName_KeepsOnlyTheFileName(string input, string expected) =>
        Assert.Equal(expected, AttachmentTypes.SafeName(input));

    [Fact]
    public void SafeName_ShortensLongNames() =>
        Assert.True(AttachmentTypes.SafeName(new string('a', 400) + ".png").Length <= 150);

    [Theory]
    [InlineData(500, "500 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void FormatSize_IsReadable(long bytes, string expected) =>
        Assert.Equal(expected, AttachmentTypes.FormatSize(bytes));
}
