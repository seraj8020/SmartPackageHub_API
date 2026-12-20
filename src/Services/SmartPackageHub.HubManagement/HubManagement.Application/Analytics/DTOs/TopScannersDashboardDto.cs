using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record TopScannersDashboardDto(
        IReadOnlyList<TopScannerDto> Items,
        int RangeDays,
        DateOnly FromDay,
        DateOnly ToDay);
}
