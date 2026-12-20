using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record SocietyCommandResult(bool Found, bool Succeeded, string Message, SocietyDetailsDto? Society);
}
