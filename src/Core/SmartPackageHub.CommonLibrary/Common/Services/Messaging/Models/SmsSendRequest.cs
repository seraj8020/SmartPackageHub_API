using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    /// <param name="TemplateKey">Transactional DLT key: LoginOtp, PickupOtp, or ParcelReady.</param>
    /// <param name="DltVariableValues">Pipe-separated values matching the registered DLT template placeholders.</param>
    [ExcludeFromCodeCoverage]
    public sealed record SmsSendRequest(
        string DestinationE164OrLocal,
        string MessageBody,
        string IdempotencyKey,
        string? SenderId = null,
        string? TemplateKey = null,
        string? DltVariableValues = null,
        IReadOnlyDictionary<string, string>? UserDefinedFields = null);
}
