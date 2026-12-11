using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace HubManagement.Application.Auth.Services
{
    public sealed class ResidentSessionStore
    {
        /// <summary>
        /// Sliding inactivity window: every session read pushes expiry out again, so active
        /// residents stay signed in until they sign out. Keep in sync with the mobile app.
        /// </summary>
        public static readonly TimeSpan IdleTimeout = TimeSpan.FromDays(90);
        private readonly IDistributedCache _cache;

        public ResidentSessionStore(IDistributedCache cache) => _cache = cache;

        public Task SetSessionAsync(
            string token,
            ResidentSession session,
            CancellationToken cancellationToken = default) =>
            _cache.SetStringAsync(
                SessionKey(token),
                JsonSerializer.Serialize(session),
                new DistributedCacheEntryOptions { SlidingExpiration = IdleTimeout },
                cancellationToken);

        public async Task<ResidentSession?> GetSessionAsync(
            string token,
            CancellationToken cancellationToken = default)
        {
            var value = await _cache.GetStringAsync(SessionKey(token), cancellationToken)
                .ConfigureAwait(false);
            return value is null ? null : JsonSerializer.Deserialize<ResidentSession>(value);
        }

        public Task RemoveSessionAsync(string token, CancellationToken cancellationToken = default) =>
            _cache.RemoveAsync(SessionKey(token), cancellationToken);

        private static string SessionKey(string token) => $"resident-session:{token}";
    }
}
