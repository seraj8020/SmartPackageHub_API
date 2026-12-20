using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record IntakeStatusResult<T>(int StatusCode, string? Error, T? Body);
}
