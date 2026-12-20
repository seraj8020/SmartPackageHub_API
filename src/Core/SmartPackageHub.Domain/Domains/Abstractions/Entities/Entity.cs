using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Domains.Abstractions.Entities
{
    [ExcludeFromCodeCoverage]
    public class Entity<T>
    {
        public T Id { get; protected set; } = default!;
    }
}
