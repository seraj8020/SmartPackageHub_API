using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record TopScannerDto(
        Guid StaffUserId,
        string DisplayName,
        int ScanCount);
}
