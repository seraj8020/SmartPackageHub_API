namespace HubManagement.Application.HubResidents.DTOs
{
#pragma warning disable CA1054, CA1056 // JSON API returns URL as a string for Web/Mobile clients.
    public sealed record ConsentNoticeDto(
        string NoticeVersion,
        string PolicyVersion,
        string PrivacyPolicyUrl);
#pragma warning restore CA1054, CA1056
}
