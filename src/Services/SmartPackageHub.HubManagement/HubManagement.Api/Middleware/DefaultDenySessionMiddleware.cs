using SmartPackageHub.HubManagement.Api.Auth;

namespace SmartPackageHub.HubManagement.Api.Middleware
{
    /// <summary>
    /// Default-deny gate: anonymous callers may only reach public login, registration,
    /// health, consent, and webhook routes. Every other API route needs a live session.
    /// </summary>
    public sealed class DefaultDenySessionMiddleware
    {
        private readonly RequestDelegate _next;

        /// <summary>Creates the middleware.</summary>
        public DefaultDenySessionMiddleware(RequestDelegate next)
        {
            ArgumentNullException.ThrowIfNull(next);
            _next = next;
        }

        /// <summary>Rejects unauthenticated calls to session-required routes.</summary>
        public async Task InvokeAsync(HttpContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (ApiEndpointAccessCatalog.IsPublic(context.Request))
            {
                await _next(context).ConfigureAwait(false);
                return;
            }

            var session = await ApiSessionAccess
                .ResolveAnySessionAsync(context, context.RequestAborted)
                .ConfigureAwait(false);
            if (session is null)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { Message = "Sign-in required." })
                    .ConfigureAwait(false);
                return;
            }

            context.Items[ApiSessionAccess.SessionKindItemKey] = session.Value;
            await _next(context).ConfigureAwait(false);
        }
    }
}
