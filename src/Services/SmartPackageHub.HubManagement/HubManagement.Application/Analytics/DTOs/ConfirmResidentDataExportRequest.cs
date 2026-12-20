using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ConfirmResidentDataExportRequest
    {
        public bool Confirmed { get; set; }
        public Guid? SocietyId { get; set; }
        public string? Q { get; set; }
        public string? Courier { get; set; }
        public DateOnly? FromDate { get; set; }
        public DateOnly? ToDate { get; set; }
        public Guid? PackageId { get; set; }
    }
}
