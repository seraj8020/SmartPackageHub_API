using System.Net;
using SmartPackageHub.Infrastructures.ActionResults;

namespace SmartPackageHub.Infrastructures.UnitTests;

public sealed class EnvelopeTests
{
    [Fact]
    public void Create_SetsStatusAndErrorMessage()
    {
        var envelope = Envelope.Create("Resident was not found.", HttpStatusCode.NotFound);

        Assert.Equal((int)HttpStatusCode.NotFound, envelope.Status);
        Assert.Equal("Resident was not found.", envelope.ErrorMessage);
        Assert.True(envelope.Timestamp <= DateTime.UtcNow);
    }

    [Fact]
    public void ToActionResult_CopiesEnvelopeStatus()
    {
        var envelope = Envelope.Create("Forbidden", HttpStatusCode.Forbidden);
        var result = envelope.ToActionResult();

        Assert.Equal((int)HttpStatusCode.Forbidden, result.StatusCode);
        Assert.Same(envelope, result.Value);
    }

    [Fact]
    public void EnvelopeObjectResult_RejectsNullEnvelope()
    {
        Assert.Throws<ArgumentNullException>(() => new EnvelopeObjectResult(null!));
    }
}
