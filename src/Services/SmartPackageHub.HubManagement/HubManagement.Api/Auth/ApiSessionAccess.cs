using HubManagement.Application.Auth.Services;
using Microsoft.AspNetCore.Mvc;

namespace SmartPackageHub.HubManagement.Api.Auth
{
    /// <summary>Reads bearer tokens and resolves the custom Redis / memory sessions.</summary>
    public static class ApiSessionAccess
    {
        /// <summary>Item key for the resolved session kind on the current request.</summary>
        public const string SessionKindItemKey = "sph.session.kind";

        /// <summary>Returns the bearer token, or null when the header is missing.</summary>
        public static string? ReadBearer(HttpRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var authorization = request.Headers.Authorization.ToString();
            return authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
        }

        /// <summary>Returns the signed-in staff user id, or empty when the bearer is not a staff session.</summary>
        public static async Task<Guid> TryStaffUserIdAsync(
            HttpContext context,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(context);
            var token = ReadBearer(context.Request);
            if (string.IsNullOrWhiteSpace(token))
                return Guid.Empty;

            var staffSessions = context.RequestServices.GetRequiredService<StaffSessionStore>();
            var staff = await staffSessions.GetSessionAsync(token, cancellationToken).ConfigureAwait(false);
            return staff?.UserId ?? Guid.Empty;
        }

        /// <summary>Resolves any live staff, resident, or admin session for the bearer token.</summary>
        public static async Task<ApiSessionKind?> ResolveAnySessionAsync(
            HttpContext context,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(context);
            var token = ReadBearer(context.Request);
            if (string.IsNullOrWhiteSpace(token))
                return null;

            var adminSessions = context.RequestServices.GetRequiredService<PlatformAdminSessionStore>();
            if (adminSessions.TryGetSession(token, out _))
                return ApiSessionKind.Admin;

            try
            {
                var staffSessions = context.RequestServices.GetRequiredService<StaffSessionStore>();
                var staff = await staffSessions.GetSessionAsync(token, cancellationToken).ConfigureAwait(false);
                if (staff is not null)
                    return ApiSessionKind.StaffOrAdmin;

                var residentSessions = context.RequestServices.GetRequiredService<ResidentSessionStore>();
                var resident = await residentSessions.GetSessionAsync(token, cancellationToken).ConfigureAwait(false);
                return resident is null ? null : ApiSessionKind.Resident;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return null;
            }
        }

        /// <summary>Authorizes the current request for the required session kind.</summary>
        public static async Task<IActionResult?> AuthorizeAsync(
            HttpContext context,
            ApiSessionKind required,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(context);
            var resolved = await ResolveAnySessionAsync(context, cancellationToken).ConfigureAwait(false);
            if (resolved is null)
                return new UnauthorizedObjectResult(new { Message = "Sign-in required." });

            context.Items[SessionKindItemKey] = resolved.Value;

            return required switch
            {
                ApiSessionKind.Any => null,
                ApiSessionKind.StaffOrAdmin when resolved is ApiSessionKind.StaffOrAdmin or ApiSessionKind.Admin => null,
                ApiSessionKind.Admin when resolved is ApiSessionKind.Admin => null,
                ApiSessionKind.Resident when resolved is ApiSessionKind.Resident => null,
                _ => new ObjectResult(new { Message = "This session cannot call this route." })
                {
                    StatusCode = StatusCodes.Status403Forbidden,
                },
            };
        }
    }
}
