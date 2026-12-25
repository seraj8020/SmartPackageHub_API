using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Returns.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class AssignPackageReturnShelfRequest
    {
        public string? ShelfCode { get; set; }
        public Guid? StaffUserId { get; set; }
    }
}
