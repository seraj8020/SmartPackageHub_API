using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record ReportsDailyPointDto(
        DateOnly Day,
        int Received,
        int Delivered,
        int Pending);
}
