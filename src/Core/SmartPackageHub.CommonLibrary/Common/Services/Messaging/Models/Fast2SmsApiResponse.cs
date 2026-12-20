using System.Text.Json.Serialization;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    [ExcludeFromCodeCoverage]
    public sealed class Fast2SmsApiResponse
    {
        [JsonPropertyName("return")]
        public bool Return { get; set; }

        [JsonPropertyName("request_id")]
        public string? RequestId { get; set; }

        [JsonPropertyName("message")]
        public IReadOnlyList<string>? Message { get; set; }
    }
}
