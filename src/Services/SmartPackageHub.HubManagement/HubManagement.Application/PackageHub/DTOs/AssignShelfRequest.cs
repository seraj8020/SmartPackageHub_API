using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.PackageHub.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class AssignShelfRequest
    {
        public string? ShelfCode { get; set; }
        public bool IsColdStorage { get; set; }
    }
}
