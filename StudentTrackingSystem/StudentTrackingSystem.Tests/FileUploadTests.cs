using StudentTrackingSystem.BLL.Domain;
using Xunit;

namespace StudentTrackingSystem.Tests;

/// <summary>
/// The upload checks. A file name is a claim: these tests hand the validator the bytes of a program
/// under a .pdf name, a zip under a .pdf name, and a real PDF, and expect the first two refused.
/// </summary>
public sealed class FileUploadTests
{
    // A Windows program: "MZ" followed by filler.
    private static byte[] ProgramBytes() =>
        new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00 };

    // A zip archive, which is what a .docx really is.
    private static byte[] ZipBytes() =>
        new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00 };

    private static byte[] PdfBytes() =>
        System.Text.Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n%%EOF\n");

    private static byte[] PngBytes() =>
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };

    [Fact]
    public void A_program_renamed_to_pdf_is_refused()
    {
        var error = UploadSignatures.Problem(".pdf", ProgramBytes());

        Assert.NotNull(error);
        Assert.Contains("contents are not .pdf", error);
    }

    [Fact]
    public void A_docx_renamed_to_pdf_is_refused()
    {
        var error = UploadSignatures.Problem(".pdf", ZipBytes());

        Assert.NotNull(error);
        Assert.Contains("contents are not .pdf", error);
    }

    [Fact]
    public void A_real_pdf_is_accepted()
    {
        Assert.Null(UploadSignatures.Problem(".pdf", PdfBytes()));
    }

    [Fact]
    public void A_real_docx_is_accepted()
    {
        Assert.Null(UploadSignatures.Problem(".docx", ZipBytes()));
    }

    [Fact]
    public void A_pdf_renamed_to_docx_is_refused()
    {
        var error = UploadSignatures.Problem(".docx", PdfBytes());

        Assert.NotNull(error);
        Assert.Contains("contents are not .docx", error);
    }

    [Fact]
    public void A_program_renamed_to_png_is_refused()
    {
        var error = UploadSignatures.Problem(".png", ProgramBytes());

        Assert.NotNull(error);
        Assert.Contains("contents are not .png", error);
    }

    [Fact]
    public void A_real_png_is_accepted()
    {
        Assert.Null(UploadSignatures.Problem(".png", PngBytes()));
    }

    [Fact]
    public void An_empty_file_is_refused()
    {
        Assert.NotNull(UploadSignatures.Problem(".pdf", Array.Empty<byte>()));
    }
}
