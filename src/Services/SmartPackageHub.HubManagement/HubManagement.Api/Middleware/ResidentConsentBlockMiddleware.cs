using HubManagement.Application.Auth.Services;
using HubManagement.Application.HubResidents.Services;

namespace SmartPackageHub.HubManagement.Api.Middleware
{
    /// <summary>
    /// After core consent is missing or withdrawn, resident mailroom APIs fail closed.
    /// Consent, profile, rights, and support stay available so the resident can re-consent.
    /// </summary>
    public sealed class ResidentConsentBlockMiddleware
    {
        public const string BlockedMessage =
            "Mailroom access is paused until you accept core service consent again.";

        private readonly RequestDelegate _next;

        public ResidentConsentBlockMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(
            HttpContext context,
            ResidentSessionStore residentSessions,
            ResidentConsentService consent)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(residentSessions);
            ArgumentNullException.ThrowIfNull(consent);

            if (ShouldSkip(context.Request.Path) ||
                !await ShouldBlockAsync(context, residentSessions, consent).ConfigureAwait(false))
            {
                await _next(context).ConfigureAwait(false);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { Message = BlockedMessage }).ConfigureAwait(false);
        }

        private static async Task<bool> ShouldBlockAsync(
            HttpContext context,
            ResidentSessionStore residentSessions,
            ResidentConsentService consent)
        {
            var token = ReadBearer(context);
            if (string.IsNullOrWhiteSpace(token))
                return false;

            try
            {
                var resident = await residentSessions.GetSessionAsync(token, context.RequestAborted)
                    .ConfigureAwait(false);
                if (resident is null)
                    return false;

                return !await consent.HasActiveCoreConsentAsync(resident.ResidentId, context.RequestAborted)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return true;
            }
        }

        private static bool ShouldSkip(PathString path)
        {
            var value = path.Value ?? string.Empty;
            if (value.StartsWith("/healthz", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("/liveness", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/auth", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/consent", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/support", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (value.Contains("/consent-status", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/profile", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/data-rights-requests", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/erasure-requests", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return value.Contains("/societies", StringComparison.OrdinalIgnoreCase)
                && !value.Contains("/packages", StringComparison.OrdinalIgnoreCase)
                && !value.Contains("/shelf", StringComparison.OrdinalIgnoreCase)
                && !value.Contains("/tower-route", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ReadBearer(HttpContext context)
        {
            var auth = context.Request.Headers.Authorization.ToString();
            return auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth["Bearer ".Length..].Trim()
                : null;
        }
    }
}
