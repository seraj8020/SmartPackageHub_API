using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class StartSocietyCoolOffRequest
    {
        public string ConfirmSocietyName { get; set; } = string.Empty;
        public int? CoolOffDays { get; set; }
    }
}
