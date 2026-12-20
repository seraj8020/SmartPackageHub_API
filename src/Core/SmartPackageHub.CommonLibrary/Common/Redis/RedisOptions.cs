using System.Diagnostics.CodeAnalysis;

namespace BankingAppDDD.Common.Redis
{
    [ExcludeFromCodeCoverage]
    public class RedisOptions
    {
        public string? ConnectionString { get; set; }
        public string? Instance { get; set; }
    }
}
