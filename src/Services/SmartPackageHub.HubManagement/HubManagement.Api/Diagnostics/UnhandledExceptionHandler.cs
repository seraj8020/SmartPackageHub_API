using Microsoft.AspNetCore.Diagnostics;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace SmartPackageHub.HubManagement.Api.Diagnostics;

/// <summary>Logs unhandled exceptions and returns a safe JSON error with the correlation id.</summary>
public sealed class UnhandledExceptionHandler : IExceptionHandler
{
    /// <summary>Client-facing text. The exception detail stays in the server log.</summary>
    public const string SafeMessage = "Something went wrong. Please try again.";

    private static readonly Action<ILogger, string, string, Exception?> LogUnhandled =
        LoggerMessage.Define<string, string>(
            LogLevel.Error,
            new EventId(1, nameof(UnhandledExceptionHandler)),
            "Unhandled exception for {Method} {Path}");

    private readonly ILogger<UnhandledExceptionHandler> _logger;

    /// <summary>Creates the handler.</summary>
    public UnhandledExceptionHandler(ILogger<UnhandledExceptionHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var correlationId = CorrelationId.Resolve(httpContext);
        LogUnhandled(_logger, httpContext.Request.Method, httpContext.Request.Path.Value ?? string.Empty, exception);

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        if (exception is ConcurrentUpdateException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            httpContext.Response.ContentType = "application/json";
            await httpContext.Response.WriteAsJsonAsync(
                new
                {
                    Message = "Already updated by another operator.",
                    traceId = correlationId,
                },
                cancellationToken).ConfigureAwait(false);
            return true;
        }

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/json";
        await httpContext.Response.WriteAsJsonAsync(
            new
            {
                Message = SafeMessage,
                traceId = correlationId,
            },
            cancellationToken).ConfigureAwait(false);
        return true;
    }
}
