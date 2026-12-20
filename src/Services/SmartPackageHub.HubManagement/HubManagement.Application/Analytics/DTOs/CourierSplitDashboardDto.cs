using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record CourierSplitDashboardDto(
        IReadOnlyList<CourierSplitSliceDto> Items,
        DateTime? AsOfUtc);
}
