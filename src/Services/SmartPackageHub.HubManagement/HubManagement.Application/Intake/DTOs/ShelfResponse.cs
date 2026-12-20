using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ShelfResponse
    {
        public Guid? ShelfId { get; set; }
        public Guid? SocietyId { get; set; }
        public string ShelfCode { get; set; } = string.Empty;
    }
}
