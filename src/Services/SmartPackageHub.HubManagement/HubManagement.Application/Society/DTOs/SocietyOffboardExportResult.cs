using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyOffboardExportResult
    {
        public bool Found { get; init; }
        public bool Succeeded { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? Json { get; init; }
        public string? FileName { get; init; }
        public SocietyOffboardStatusDto? Status { get; init; }

        public static SocietyOffboardExportResult Missing() =>
            new() { Found = false, Succeeded = false, Message = "Society was not found." };

        public static SocietyOffboardExportResult Fail(string message) =>
            new() { Found = true, Succeeded = false, Message = message };

        public static SocietyOffboardExportResult Ok(string json, string fileName, SocietyOffboardStatusDto status) =>
            new()
            {
                Found = true,
                Succeeded = true,
                Message = "Export pack generated.",
                Json = json,
                FileName = fileName,
                Status = status,
            };
    }
}
