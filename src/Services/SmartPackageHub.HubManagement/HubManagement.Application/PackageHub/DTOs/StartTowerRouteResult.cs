using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.PackageHub.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record StartTowerRouteResult(
        bool SocietyFound,
        bool Succeeded,
        string Message,
        int DispatchedCount,
        IReadOnlyList<Guid> PackageIds);
}
