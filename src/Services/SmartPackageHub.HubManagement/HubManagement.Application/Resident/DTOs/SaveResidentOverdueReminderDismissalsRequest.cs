using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SaveResidentOverdueReminderDismissalsRequest
    {
        public IReadOnlyList<Guid> PackageIds { get; init; } = Array.Empty<Guid>();
    }
}
