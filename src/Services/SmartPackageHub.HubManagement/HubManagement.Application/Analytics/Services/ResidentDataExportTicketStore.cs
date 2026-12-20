using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace HubManagement.Application.Analytics.Services
{
    /// <summary>Single-use, short-lived export tickets. The download URL is useless after expiry or first use.</summary>
    public sealed class ResidentDataExportTicketStore
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

        private readonly ConcurrentDictionary<string, ResidentDataExportTicket> _tickets = new(StringComparer.Ordinal);

        public ResidentDataExportTicket Issue(
            Guid actorUserId,
            string fileName,
            string contentType,
            byte[] content)
        {
            ArgumentNullException.ThrowIfNull(fileName);
            ArgumentNullException.ThrowIfNull(contentType);
            ArgumentNullException.ThrowIfNull(content);
            PurgeExpired();
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var ticket = new ResidentDataExportTicket(
                token,
                actorUserId,
                fileName,
                contentType,
                content,
                DateTime.UtcNow.Add(Lifetime));
            _tickets[token] = ticket;
            return ticket;
        }

        public bool TryRedeem(string? token, Guid actorUserId, out ResidentDataExportTicket? ticket)
        {
            ticket = null;
            if (string.IsNullOrWhiteSpace(token))
                return false;

            var key = token.Trim();
            if (!_tickets.TryGetValue(key, out var found))
                return false;
            if (found.ExpiresAtUtc <= DateTime.UtcNow)
            {
                _tickets.TryRemove(key, out _);
                return false;
            }

            if (found.ActorUserId != actorUserId)
                return false;
            if (!_tickets.TryRemove(key, out found))
                return false;

            ticket = found;
            return true;
        }

        private void PurgeExpired()
        {
            var now = DateTime.UtcNow;
            foreach (var pair in _tickets)
            {
                if (pair.Value.ExpiresAtUtc <= now)
                    _tickets.TryRemove(pair.Key, out _);
            }
        }
    }
}
