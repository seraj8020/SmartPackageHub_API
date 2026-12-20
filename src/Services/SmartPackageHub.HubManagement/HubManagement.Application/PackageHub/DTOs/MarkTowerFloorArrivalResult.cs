using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.PackageHub.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record MarkTowerFloorArrivalResult(
        bool SocietyFound,
        bool Succeeded,
        string Message,
        int LoggedCount,
        IReadOnlyList<Guid> PackageIds);
}
