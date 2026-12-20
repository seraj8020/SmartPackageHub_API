using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    /// <summary>
    /// Client-submitted consent acceptance (register / login / re-prompt).
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class ResidentConsentAcceptanceDto
    {
        public bool CoreService { get; init; }
        public bool Marketing { get; init; }
        public bool Analytics { get; init; }
        public string NoticeVersion { get; init; } = string.Empty;
        public string PolicyVersion { get; init; } = string.Empty;
        public string Channel { get; init; } = string.Empty;
    }
}
