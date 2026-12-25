using System.Diagnostics;

namespace SmartPackageHub.HubManagement.Api.Diagnostics;

/// <summary>Request correlation id shared by logs, traces, and error responses.</summary>
public static class CorrelationId
{
    /// <summary>Header accepted from callers and returned on every response.</summary>
    public const string HeaderName = "X-Correlation-Id";

    /// <summary>HttpContext item that stores the resolved correlation id.</summary>
    public const string ItemKey = "CorrelationId";

    private const int MinLength = 8;
    private const int MaxLength = 128;

    /// <summary>Returns the correlation id already assigned to this request.</summary>
    public static string Resolve(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Items.TryGetValue(ItemKey, out var stored) &&
            stored is string existing &&
            existing.Length > 0)
        {
            return existing;
        }

        return context.TraceIdentifier;
    }

    /// <summary>Accepts a caller-supplied id only when it is safe to write into logs.</summary>
    public static bool IsSafe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length is < MinLength or > MaxLength)
        {
            return false;
        }

        return value.All(static character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
    }

    /// <summary>Chooses the caller id, otherwise the current trace id, otherwise a new id.</summary>
    public static string Create(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var incoming = context.Request.Headers[HeaderName].ToString();
        if (IsSafe(incoming))
        {
            return incoming;
        }

        var traceId = Activity.Current?.TraceId.ToString();
        if (!string.IsNullOrWhiteSpace(traceId) &&
            !string.Equals(traceId, "00000000000000000000000000000000", StringComparison.Ordinal))
        {
            return traceId;
        }

        return Guid.NewGuid().ToString("N");
    }
}
