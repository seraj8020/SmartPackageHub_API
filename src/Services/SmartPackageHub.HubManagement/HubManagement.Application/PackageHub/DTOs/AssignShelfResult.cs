using HubManagement.Application.Intake.DTOs;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.PackageHub.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class AssignShelfResult
    {
        public bool Found { get; init; }
        public bool Succeeded { get; init; }
        public bool Conflict { get; init; }
        public string? Message { get; init; }
        public ConfirmIntakeResponse? Receipt { get; init; }
    }
}
