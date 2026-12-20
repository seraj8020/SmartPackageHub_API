using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record ShelfCommandResult(bool Found, bool Succeeded, string Message, SocietyShelfDto? Shelf);
}
