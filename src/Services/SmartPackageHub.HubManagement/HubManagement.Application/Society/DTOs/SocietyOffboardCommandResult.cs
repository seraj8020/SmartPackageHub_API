using HubManagement.Core.Hubs.Entities;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyOffboardCommandResult
    {
        public bool Found { get; init; }
        public bool Succeeded { get; init; }
        public string Message { get; init; } = string.Empty;
        public SocietyOffboardStatusDto? Status { get; init; }

        public static SocietyOffboardCommandResult Missing() =>
            new() { Found = false, Succeeded = false, Message = "Society was not found." };

        public static SocietyOffboardCommandResult Fail(string message) =>
            new() { Found = true, Succeeded = false, Message = message };

        public static SocietyOffboardCommandResult Ok(string message, Society society) =>
            new()
            {
                Found = true,
                Succeeded = true,
                Message = message,
                Status = SocietyOffboardStatusDto.From(society),
            };
    }
}
