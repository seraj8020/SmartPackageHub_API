using System.Text.Json.Serialization;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Messaging.Models
{
    [ExcludeFromCodeCoverage]
    public sealed class RecaptchaVerifyResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("score")]
        public double? Score { get; set; }
    }
}
