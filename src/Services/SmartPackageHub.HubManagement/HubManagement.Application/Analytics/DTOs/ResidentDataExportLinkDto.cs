using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ResidentDataExportLinkDto
    {
        public string DownloadPath { get; set; } = string.Empty;
        public DateTime ExpiresAtUtc { get; set; }
        public string FileName { get; set; } = string.Empty;
    }
}
