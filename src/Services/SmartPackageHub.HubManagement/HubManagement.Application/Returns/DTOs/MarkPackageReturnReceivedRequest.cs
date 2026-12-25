using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Returns.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class MarkPackageReturnReceivedRequest
    {
        public Guid? StaffUserId { get; set; }
    }
}
