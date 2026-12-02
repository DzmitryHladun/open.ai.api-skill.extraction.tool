using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Interfaces;
using Skill.Extraction.Tool.Api.Models.CvExtractions;
using Skill.Extraction.Tool.Api.Services.CvExtraction;
using Skill.Extraction.Tool.Api.Services.CvParsing;
using Skill.Extraction.Tool.Tests.Support;

namespace Skill.Extraction.Tool.Tests.CvExtraction;

[TestClass]
public sealed class CvExtractionServiceTests
{
    private static readonly byte[] MinimalPdf = Encoding.ASCII.GetBytes("%PDF-1.7\n%%EOF");

    private readonly FakeCvParser _parser = new();
    private CvExtractionService Service => new(_parser);

    private Task<CvExtractionResponse> ExtractAsync(byte[] content, string fileName = "cv.pdf", long? declaredSize = null)
    {
        var stream = new MemoryStream(content);
        return Service.ExtractAsync(stream, fileName, declaredSize ?? content.Length, CancellationToken.None);
    }

    [TestMethod]
    public async Task ExtractAsync_ValidPdf_ReturnsParsedData()
    {
        _parser.Result = new CvParsingResult("person@example.com", "Alex", "Rivers", [new ExtractedSkill("C#", 0.9m), new ExtractedSkill("Azure", null)]);

        var response = await ExtractAsync(MinimalPdf);

        Assert.AreEqual("person@example.com", response.Email);
        Assert.AreEqual("Alex", response.FirstName);
        Assert.AreEqual("Rivers", response.LastName);
        CollectionAssert.AreEqual(
            new[] { new ExtractedSkillResponse("C#", 0.9m), new ExtractedSkillResponse("Azure", null) },
            response.Skills.ToList());
    }

    [TestMethod]
    public async Task ExtractAsync_WrongExtension_Throws()
    {
        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() => ExtractAsync(MinimalPdf, "cv.txt"));

        Assert.AreEqual("Only PDF files are supported.", ex.Message);
        Assert.AreEqual(0, _parser.Calls);
    }

    [TestMethod]
    public async Task ExtractAsync_PdfExtensionButNotPdfContent_Throws()
    {
        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() =>
            ExtractAsync(Encoding.ASCII.GetBytes("just some text renamed to .pdf")));

        Assert.AreEqual("The file is not a valid PDF.", ex.Message);
        Assert.AreEqual(0, _parser.Calls);
    }

    [TestMethod]
    public async Task ExtractAsync_DeclaredSizeTooLarge_Throws()
    {
        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() =>
            ExtractAsync(MinimalPdf, declaredSize: CvExtractionService.MaxFileSizeBytes + 1));

        Assert.AreEqual("File size must be 5 MB or less.", ex.Message);
    }

    [TestMethod]
    public async Task ExtractAsync_ActualContentLargerThanDeclared_Throws()
    {
        var oversized = new byte[CvExtractionService.MaxFileSizeBytes + 1];
        MinimalPdf.CopyTo(oversized, 0);

        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() =>
            ExtractAsync(oversized, declaredSize: 100));

        Assert.AreEqual("File size must be 5 MB or less.", ex.Message);
        Assert.AreEqual(0, _parser.Calls);
    }

    [TestMethod]
    public async Task ExtractAsync_EmptyFile_Throws()
    {
        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() => ExtractAsync([]));

        Assert.AreEqual("File is empty.", ex.Message);
    }

    [TestMethod]
    [DataRow(null, "Alex", "Rivers", "Could not find an email address in the CV.")]
    [DataRow("person@example.com", " ", "Rivers", "Could not find a first name in the CV.")]
    [DataRow("person@example.com", "Alex", null, "Could not find a last name in the CV.")]
    public async Task ExtractAsync_MissingRequiredField_ThrowsUnprocessable(string? email, string? firstName, string? lastName, string expectedMessage)
    {
        _parser.Result = new CvParsingResult(email, firstName, lastName, []);

        var ex = await Assert.ThrowsExactlyAsync<UnprocessableContentException>(() => ExtractAsync(MinimalPdf));

        Assert.AreEqual(expectedMessage, ex.Message);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task ExtractAsync_MissingFileName_Throws(string fileName)
    {
        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() => ExtractAsync(MinimalPdf, fileName));

        Assert.AreEqual("File name is required.", ex.Message);
    }

    [TestMethod]
    [DataRow("CV.PDF")]
    [DataRow("my.cv.Pdf")]
    public async Task ExtractAsync_PdfExtensionIsCaseInsensitive(string fileName)
    {
        var response = await ExtractAsync(MinimalPdf, fileName);

        Assert.AreEqual("person@example.com", response.Email);
    }

    [TestMethod]
    public async Task ExtractAsync_FileExactlyAtLimit_IsAccepted()
    {
        var atLimit = new byte[CvExtractionService.MaxFileSizeBytes];
        MinimalPdf.CopyTo(atLimit, 0);

        var response = await ExtractAsync(atLimit);

        Assert.AreEqual(1, _parser.Calls);
        Assert.AreEqual("person@example.com", response.Email);
    }

    [TestMethod]
    public async Task ExtractAsync_ParserFailure_Propagates()
    {
        _parser.Throw = new ExternalServiceException("The CV extraction service failed. Try again later.");

        await Assert.ThrowsExactlyAsync<ExternalServiceException>(() => ExtractAsync(MinimalPdf));
    }

    [TestMethod]
    public async Task ExtractAsync_PassesTheWholeFileToTheParser()
    {
        var content = Encoding.ASCII.GetBytes("%PDF-1.7\n" + new string('x', 200_000));
        var parser = new CapturingParser();

        await new CvExtractionService(parser).ExtractAsync(new MemoryStream(content), "cv.pdf", content.Length, CancellationToken.None);

        CollectionAssert.AreEqual(content, parser.Received);
    }

    private sealed class CapturingParser : ICvParser
    {
        public byte[] Received { get; private set; } = [];

        public Task<CvParsingResult> ParseAsync(ReadOnlyMemory<byte> pdf, string fileName, CancellationToken cancellationToken)
        {
            Received = pdf.ToArray();
            return Task.FromResult(new CvParsingResult("a@b.com", "A", "B", []));
        }
    }
}
