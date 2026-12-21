using Microsoft.Extensions.Options;

namespace HubManagement.Application.UnitTests;

internal sealed class StaticOptions<T> : IOptionsMonitor<T>
    where T : class
{
    public StaticOptions(T value) => CurrentValue = value;

    public T CurrentValue { get; }

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}
