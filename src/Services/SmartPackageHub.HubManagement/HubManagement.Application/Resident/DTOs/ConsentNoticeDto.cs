using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
#pragma warning disable CA1054, CA1056 // JSON API returns URL as a string for Web/Mobile clients.
    [ExcludeFromCodeCoverage]
    public sealed record ConsentNoticeDto(
        string NoticeVersion,
        string PolicyVersion,
        string PrivacyPolicyUrl);
#pragma warning restore CA1054, CA1056
}
