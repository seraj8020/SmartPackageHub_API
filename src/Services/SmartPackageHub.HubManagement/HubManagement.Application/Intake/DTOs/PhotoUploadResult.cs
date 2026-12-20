using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record PhotoUploadResult(bool Succeeded, string? Error, PhotoUploadResponse? Body);
}
