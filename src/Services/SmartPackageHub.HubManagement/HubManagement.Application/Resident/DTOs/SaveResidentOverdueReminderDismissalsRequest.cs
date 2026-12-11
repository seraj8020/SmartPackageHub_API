namespace HubManagement.Application.HubResidents.DTOs
{
    public sealed class SaveResidentOverdueReminderDismissalsRequest
    {
        public IReadOnlyList<Guid> PackageIds { get; init; } = Array.Empty<Guid>();
    }
}
