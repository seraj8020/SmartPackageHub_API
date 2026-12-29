using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;

namespace SmartPackageHub.HubManagement.Api.Middleware
{
    /// <summary>
    /// Queues large photo uploads so a burst of staff intakes cannot exhaust the QA VM
    /// and reset in-flight connections.
    /// </summary>
    public sealed class PhotoUploadConcurrencyMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly PhotoUploadConcurrencyGate _gate;

        /// <summary>Creates the middleware.</summary>
        public PhotoUploadConcurrencyMiddleware(RequestDelegate next, PhotoUploadConcurrencyGate gate)
        {
            ArgumentNullException.ThrowIfNull(next);
            ArgumentNullException.ThrowIfNull(gate);
            _next = next;
            _gate = gate;
        }

        /// <summary>Limits concurrent photo and damage uploads.</summary>
        public async Task InvokeAsync(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (!IsPhotoUpload(context.Request))
            {
                await _next(context).ConfigureAwait(false);
                return;
            }

            // Large photo bodies can arrive slowly while many uploads are queued.
            // The default Kestrel minimum data rate would otherwise abort those sockets.
            var minRate = context.Features.Get<IHttpMinRequestBodyDataRateFeature>();
            if (minRate is not null)
            {
                minRate.MinDataRate = null;
            }

            if (!await _gate.TryEnterAsync(context.RequestAborted).ConfigureAwait(false))
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                context.Response.Headers.RetryAfter = "2";
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { Message = "Photo upload is busy. Retry shortly." })
                    .ConfigureAwait(false);
                return;
            }

            try
            {
                await _next(context).ConfigureAwait(false);
            }
            finally
            {
                _gate.Exit();
            }
        }

        /// <summary>Returns true for arrival photo and damage photo POSTs.</summary>
        public static bool IsPhotoUpload(HttpRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!HttpMethods.IsPost(request.Method))
                return false;

            var path = request.Path.Value ?? string.Empty;
            if (path.EndsWith("/intake/photos", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/intake/photos/base64", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2 &&
                   parts[^1].Equals("damage", StringComparison.OrdinalIgnoreCase) &&
                   parts[^2].Length > 0 &&
                   parts.Any(part => part.Equals("intake", StringComparison.OrdinalIgnoreCase));
        }
    }
}
