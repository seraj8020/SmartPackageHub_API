using System.Diagnostics;
using Serilog.Context;
using SmartPackageHub.HubManagement.Api.Diagnostics;

namespace SmartPackageHub.HubManagement.Api.Middleware;

/// <summary>Assigns a correlation id, returns it on the response, and counts HTTP 5xx responses.</summary>
public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private readonly OperationalErrorCounter _errors;

    /// <summary>Creates the middleware.</summary>
    public CorrelationIdMiddleware(RequestDelegate next, OperationalErrorCounter errors)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(errors);
        _next = next;
        _errors = errors;
    }

    /// <summary>Resolves the correlation id before the rest of the pipeline runs.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var correlationId = CorrelationId.Create(context);
        context.Items[CorrelationId.ItemKey] = correlationId;
        context.TraceIdentifier = correlationId;
        Activity.Current?.SetTag("correlation.id", correlationId);
        context.Response.OnStarting(static state =>
        {
            var httpContext = (HttpContext)state!;
            httpContext.Response.Headers[CorrelationId.HeaderName] = CorrelationId.Resolve(httpContext);
            return Task.CompletedTask;
        }, context);

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("TraceId", Activity.Current?.TraceId.ToString() ?? correlationId))
        {
            try
            {
                await _next(context).ConfigureAwait(false);
            }
            finally
            {
                if (context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
                {
                    _errors.Record();
                }
            }
        }
    }
}
