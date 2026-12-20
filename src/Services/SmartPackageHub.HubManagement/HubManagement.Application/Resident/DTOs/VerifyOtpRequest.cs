using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class VerifyOtpRequest
    {
        public string Code { get; set; } = string.Empty;
    }
}
