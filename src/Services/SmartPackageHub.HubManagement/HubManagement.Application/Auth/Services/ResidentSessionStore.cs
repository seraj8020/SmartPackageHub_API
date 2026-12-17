using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace HubManagement.Application.Auth.Services
{
    public sealed class ResidentSessionStore
    {
        /// <summary>
        /// Sliding inactivity window: every session write pushes expiry out again, so active
        /// residents stay signed in until they sign out. Keep in sync with the mobile app.
        /// </summary>
        public static readonly TimeSpan IdleTimeout = TimeSpan.FromDays(90);
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly IDistributedCache _cache;

        public ResidentSessionStore(IDistributedCache cache) => _cache = cache;

        public async Task SetSessionAsync(
            string token,
            ResidentSession session,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(session);

            var generation = await GetGenerationAsync(session.ResidentId, cancellationToken)
                .ConfigureAwait(false);
            var payload = session with { Generation = generation };

            await _cache.SetStringAsync(
                    SessionKey(token),
                    JsonSerializer.Serialize(payload, JsonOptions),
                    new DistributedCacheEntryOptions { SlidingExpiration = IdleTimeout },
                    cancellationToken)
                .ConfigureAwait(false);

            await AddTokenToIndexAsync(session.ResidentId, token, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Clears the soft-erase revoke fence so OTP login can mint a new session
        /// (e.g. admin reactivated the same resident). Do not call from legacy session bootstrap.
        /// </summary>
        public Task ClearRevocationAsync(Guid residentId, CancellationToken cancellationToken = default) =>
            residentId == Guid.Empty
                ? Task.CompletedTask
                : _cache.RemoveAsync(RevokedKey(residentId), cancellationToken);

        public async Task<ResidentSession?> GetSessionAsync(
            string token,
            CancellationToken cancellationToken = default)
        {
            var value = await _cache.GetStringAsync(SessionKey(token), cancellationToken)
                .ConfigureAwait(false);
            if (value is null)
                return null;

            ResidentSession? session;
            try
            {
                session = JsonSerializer.Deserialize<ResidentSession>(value, JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }

            if (session is null || session.ResidentId == Guid.Empty)
                return null;

            if (await IsRevokedAsync(session.ResidentId, cancellationToken).ConfigureAwait(false))
                return null;

            var generation = await GetGenerationAsync(session.ResidentId, cancellationToken)
                .ConfigureAwait(false);
            if (session.Generation != generation)
                return null;

            return session;
        }

        public async Task RemoveSessionAsync(string token, CancellationToken cancellationToken = default)
        {
            var existing = await _cache.GetStringAsync(SessionKey(token), cancellationToken)
                .ConfigureAwait(false);
            await _cache.RemoveAsync(SessionKey(token), cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(existing))
                return;

            try
            {
                var session = JsonSerializer.Deserialize<ResidentSession>(existing, JsonOptions);
                if (session is not null && session.ResidentId != Guid.Empty)
                {
                    await RemoveTokenFromIndexAsync(session.ResidentId, token, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            catch (JsonException)
            {
                // Token blob unreadable — session key already removed.
            }
        }

        /// <summary>
        /// Force sign-out everywhere for this resident (admin approve / soft erase).
        /// Bumps generation, sets a revoke fence, and deletes known token keys.
        /// </summary>
        public async Task InvalidateAllSessionsForResidentAsync(
            Guid residentId,
            CancellationToken cancellationToken = default)
        {
            if (residentId == Guid.Empty)
                return;

            var generation = await GetGenerationAsync(residentId, cancellationToken)
                .ConfigureAwait(false);
            await SetGenerationAsync(residentId, generation + 1, cancellationToken)
                .ConfigureAwait(false);

            await _cache.SetStringAsync(
                    RevokedKey(residentId),
                    "1",
                    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = IdleTimeout },
                    cancellationToken)
                .ConfigureAwait(false);

            var indexKey = TokenIndexKey(residentId);
            var indexJson = await _cache.GetStringAsync(indexKey, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(indexJson))
            {
                try
                {
                    var tokens = JsonSerializer.Deserialize<List<string>>(indexJson, JsonOptions)
                        ?? new List<string>();
                    foreach (var token in tokens.Where(static t => !string.IsNullOrWhiteSpace(t)))
                    {
                        await _cache.RemoveAsync(SessionKey(token), cancellationToken)
                            .ConfigureAwait(false);
                    }
                }
                catch (JsonException)
                {
                    // Index corrupt — generation + revoke fence still kill old sessions on read.
                }
            }

            await _cache.RemoveAsync(indexKey, cancellationToken).ConfigureAwait(false);
        }

        public Task<bool> IsRevokedAsync(Guid residentId, CancellationToken cancellationToken = default) =>
            IsRevokedCoreAsync(residentId, cancellationToken);

        private async Task<bool> IsRevokedCoreAsync(Guid residentId, CancellationToken cancellationToken)
        {
            var value = await _cache.GetStringAsync(RevokedKey(residentId), cancellationToken)
                .ConfigureAwait(false);
            return !string.IsNullOrEmpty(value);
        }

        private async Task<int> GetGenerationAsync(Guid residentId, CancellationToken cancellationToken)
        {
            var raw = await _cache.GetStringAsync(GenerationKey(residentId), cancellationToken)
                .ConfigureAwait(false);
            return int.TryParse(
                raw,
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out var generation)
                ? generation
                : 0;
        }

        private Task SetGenerationAsync(
            Guid residentId,
            int generation,
            CancellationToken cancellationToken) =>
            _cache.SetStringAsync(
                GenerationKey(residentId),
                generation.ToString(System.Globalization.CultureInfo.InvariantCulture),
                new DistributedCacheEntryOptions { SlidingExpiration = IdleTimeout },
                cancellationToken);

        private async Task AddTokenToIndexAsync(
            Guid residentId,
            string token,
            CancellationToken cancellationToken)
        {
            var indexKey = TokenIndexKey(residentId);
            var existing = await _cache.GetStringAsync(indexKey, cancellationToken)
                .ConfigureAwait(false);
            var tokens = new List<string>();
            if (!string.IsNullOrWhiteSpace(existing))
            {
                try
                {
                    tokens = JsonSerializer.Deserialize<List<string>>(existing, JsonOptions)
                        ?? new List<string>();
                }
                catch (JsonException)
                {
                    tokens = new List<string>();
                }
            }

            if (!tokens.Exists(t => string.Equals(t, token, StringComparison.Ordinal)))
                tokens.Add(token);

            await _cache.SetStringAsync(
                    indexKey,
                    JsonSerializer.Serialize(tokens, JsonOptions),
                    new DistributedCacheEntryOptions { SlidingExpiration = IdleTimeout },
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task RemoveTokenFromIndexAsync(
            Guid residentId,
            string token,
            CancellationToken cancellationToken)
        {
            var indexKey = TokenIndexKey(residentId);
            var existing = await _cache.GetStringAsync(indexKey, cancellationToken)
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(existing))
                return;

            List<string> tokens;
            try
            {
                tokens = JsonSerializer.Deserialize<List<string>>(existing, JsonOptions)
                    ?? new List<string>();
            }
            catch (JsonException)
            {
                await _cache.RemoveAsync(indexKey, cancellationToken).ConfigureAwait(false);
                return;
            }

            tokens.RemoveAll(t => string.Equals(t, token, StringComparison.Ordinal));
            if (tokens.Count == 0)
            {
                await _cache.RemoveAsync(indexKey, cancellationToken).ConfigureAwait(false);
                return;
            }

            await _cache.SetStringAsync(
                    indexKey,
                    JsonSerializer.Serialize(tokens, JsonOptions),
                    new DistributedCacheEntryOptions { SlidingExpiration = IdleTimeout },
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private static string SessionKey(string token) => $"resident-session:{token}";
        private static string TokenIndexKey(Guid residentId) => $"resident-session-index:{residentId:N}";
        private static string GenerationKey(Guid residentId) => $"resident-session-gen:{residentId:N}";
        private static string RevokedKey(Guid residentId) => $"resident-session-revoked:{residentId:N}";
    }
}
