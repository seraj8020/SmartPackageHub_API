using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record WeeklyTrendPointDto(
        DateOnly Day,
        string Label,
        int Received,
        int Delivered,
        int Pending);
}
