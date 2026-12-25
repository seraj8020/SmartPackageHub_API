using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class CreateErasureRequestDto
    {
        /// <summary>Resident must explicitly confirm erase intent.</summary>
        public bool Confirmed { get; set; }
    }
}
