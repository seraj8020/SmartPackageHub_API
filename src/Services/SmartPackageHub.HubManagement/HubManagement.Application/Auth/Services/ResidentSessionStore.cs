using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace HubManagement.Application.Auth.Services
{
    public sealed class ResidentSessionStore
    {
        public static readonly TimeSpan SessionTtl = TimeSpan.FromDays(30);
        private readonly IDistributedCache _cache;

        public ResidentSessionStore(IDistributedCache cache) => _cache = cache;

        public Task SetSessionAsync(
            string token,
            ResidentSession session,
            CancellationToken cancellationToken = default) =>
            _cache.SetStringAsync(
                SessionKey(token),
                JsonSerializer.Serialize(session),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = SessionTtl },
                cancellationToken);

        public async Task<ResidentSession?> GetSessionAsync(
            string token,
            CancellationToken cancellationToken = default)
        {
            var value = await _cache.GetStringAsync(SessionKey(token), cancellationToken)
                .ConfigureAwait(false);
            return value is null ? null : JsonSerializer.Deserialize<ResidentSession>(value);
        }

        private static string SessionKey(string token) => $"resident-session:{token}";
    }
}
