using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record ResidentOverdueReminderDismissalDto(Guid PackageId, DateTime DismissedAtUtc);
}
