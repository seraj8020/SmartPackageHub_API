using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.ReturnPolicies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class MarketplaceReturnPolicyResult
    {
        public int StatusCode { get; init; } = 200;
        public string? Message { get; init; }
        public MarketplaceReturnPolicyDto? Policy { get; init; }

        public static MarketplaceReturnPolicyResult Ok(MarketplaceReturnPolicyDto policy, int statusCode = 200) =>
            new() { StatusCode = statusCode, Policy = policy };

        public static MarketplaceReturnPolicyResult OkMessage(string message) =>
            new() { StatusCode = 200, Message = message };

        public static MarketplaceReturnPolicyResult Fail(int statusCode, string message) =>
            new() { StatusCode = statusCode, Message = message };
    }
}
