using HubManagement.Application.Societies.DTOs;
using Microsoft.Extensions.Caching.Memory;

namespace HubManagement.Application.Societies.Services
{
    /// <summary>Short-lived cache for the societies list used by every admin screen.</summary>
    public sealed class SocietiesListCache
    {
        private const string CacheKey = "societies-list";
        private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
        private readonly IMemoryCache _cache;

        public SocietiesListCache(IMemoryCache cache)
        {
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        public bool TryGet(out IReadOnlyList<SocietyDetailsDto> societies)
        {
            if (_cache.TryGetValue(CacheKey, out IReadOnlyList<SocietyDetailsDto>? cached) && cached is not null)
            {
                societies = cached;
                return true;
            }

            societies = [];
            return false;
        }

        public void Set(IReadOnlyList<SocietyDetailsDto> societies)
        {
            ArgumentNullException.ThrowIfNull(societies);
            _cache.Set(CacheKey, societies, Ttl);
        }

        public void Invalidate() => _cache.Remove(CacheKey);
    }
}
