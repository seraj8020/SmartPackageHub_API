using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record RollupAnalyticsDailyResult(
        DateOnly Day,
        int SocietiesProcessed,
        int RowsUpserted,
        string Message);
}
