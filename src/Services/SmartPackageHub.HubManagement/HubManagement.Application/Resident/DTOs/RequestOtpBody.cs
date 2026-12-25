using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class RequestOtpBody
    {
        public string? RecaptchaToken { get; set; }
    }
}
