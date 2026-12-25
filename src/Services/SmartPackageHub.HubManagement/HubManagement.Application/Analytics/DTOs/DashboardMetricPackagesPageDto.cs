using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record DashboardMetricPackagesPageDto(
        IReadOnlyList<DashboardMetricPackageDto> Items,
        int TotalCount,
        int Page,
        int PageSize);
}
