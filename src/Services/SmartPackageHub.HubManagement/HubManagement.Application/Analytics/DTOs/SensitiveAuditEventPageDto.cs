using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SensitiveAuditEventPageDto
    {
        public IReadOnlyList<SensitiveAuditEventDto> Items { get; set; } = Array.Empty<SensitiveAuditEventDto>();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }
}
