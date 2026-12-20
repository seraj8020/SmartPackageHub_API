using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class RequestResidentLoginOtpRequest
    {
        public string? PhoneNumber { get; set; }
    }
}
