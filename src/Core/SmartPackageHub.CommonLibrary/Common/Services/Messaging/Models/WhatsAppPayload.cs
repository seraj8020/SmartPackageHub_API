using System.Text.Json.Serialization;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    [ExcludeFromCodeCoverage]
    public sealed record WhatsAppPayload(
            [property: JsonPropertyName("to")] string To,
            [property: JsonPropertyName("body")] string Body,
            [property: JsonPropertyName("idempotencyKey")] string IdempotencyKey);
}
