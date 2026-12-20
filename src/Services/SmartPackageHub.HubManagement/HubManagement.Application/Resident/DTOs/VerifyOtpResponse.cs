using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record VerifyOtpResponse(bool ResidentFound, bool Succeeded, string Message);
}
