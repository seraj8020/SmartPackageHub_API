using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    /// <summary>Packages to show in today's collection reminder; <c>ReminderSlotUtc</c> is the slot they belong to.</summary>
    [ExcludeFromCodeCoverage]
    public sealed record ResidentDueOverdueRemindersDto(
        DateTime? ReminderSlotUtc,
        IReadOnlyList<Guid> PackageIds);
}
