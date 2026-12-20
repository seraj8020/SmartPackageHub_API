using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class WipeSocietyOffboardRequest
    {
        public string ConfirmSocietyName { get; set; } = string.Empty;
    }
}
