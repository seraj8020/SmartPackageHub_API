using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class VerifyResidentLoginOtpRequest
    {
        public string? PhoneNumber { get; set; }
        public string? Otp { get; set; }
    }
}
