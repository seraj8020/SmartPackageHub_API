namespace HubManagement.Application.HubResidents.DTOs
{
    public sealed record ResidentOverdueReminderDismissalDto(Guid PackageId, DateTime DismissedAtUtc);
}
