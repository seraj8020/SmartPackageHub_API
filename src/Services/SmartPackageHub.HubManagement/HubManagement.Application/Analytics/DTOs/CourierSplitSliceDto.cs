using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record CourierSplitSliceDto(
        string Courier,
        int Count,
        double Percent);

}
