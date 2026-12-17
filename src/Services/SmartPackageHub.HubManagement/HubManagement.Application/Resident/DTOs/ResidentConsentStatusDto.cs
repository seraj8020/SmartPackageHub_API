namespace HubManagement.Application.HubResidents.DTOs
{
#pragma warning disable CA1054, CA1056 // JSON API returns URL as a string for Web/Mobile clients.
    public sealed record ResidentConsentStatusDto(
        bool ConsentRequired,
        string CurrentNoticeVersion,
        string CurrentPolicyVersion,
        string? AcceptedNoticeVersion,
        string? AcceptedPolicyVersion,
        string PrivacyPolicyUrl);
#pragma warning restore CA1054, CA1056
}
