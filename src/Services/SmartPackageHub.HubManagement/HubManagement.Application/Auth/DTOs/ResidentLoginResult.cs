using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Auth.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record ResidentLoginResult(
        bool Succeeded,
        bool NotFound,
        string? Token,
        Guid? ResidentId,
        Guid? SocietyId,
        string? FullName,
        string? PhoneNumber,
        string? TowerWing,
        string? FlatNumber,
        string Role,
        string Message,
        bool ConsentRequired = false);
}
