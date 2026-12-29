using Microsoft.AspNetCore.Http;

namespace SmartPackageHub.HubManagement.Api.Auth
{
    /// <summary>
    /// Classifies Hub API routes as anonymous or session-required.
    /// Anonymous routes are login, registration, health, consent notice, and the SMS webhook.
    /// Every other API route requires a valid staff, resident, or admin session.
    /// </summary>
    public static class ApiEndpointAccessCatalog
    {
        /// <summary>Routes that may be called before sign-in.</summary>
        public static readonly IReadOnlyList<string> PublicRoutes =
        [
            "GET /healthz",
            "GET /liveness",
            "GET /swagger",
            "GET /api/v{version}/consent/notice",
            "GET /api/v{version}/societies",
            "POST /api/v{version}/auth/resident/otp/request",
            "POST /api/v{version}/auth/resident/otp/verify",
            "POST /api/v{version}/auth/resident/logout",
            "POST /api/v{version}/auth/staff/login",
            "POST /api/v{version}/auth/platform/login",
            "POST /api/v{version}/auth/platform/mfa/verify",
            "POST /api/v{version}/auth/platform/password/forgot",
            "POST /api/v{version}/auth/platform/password/reset",
            "POST /api/v{version}/auth/platform/username/forgot",
            "POST /api/v{version}/residents/addresident",
            "POST /api/v{version}/webhooks/fast2sms",
        ];

        /// <summary>Returns true when the request may proceed without a session.</summary>
        public static bool IsPublic(HttpRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (HttpMethods.IsOptions(request.Method))
                return true;

            var path = Normalize(request.Path);
            if (path.StartsWith("/healthz", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/liveness", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase) ||
                path.Equals("/__integration/throw", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!TryGetApiRelativePath(path, out var relative))
                return false;

            var method = request.Method;
            if (HttpMethods.IsGet(method) &&
                (relative.Equals("consent/notice", StringComparison.OrdinalIgnoreCase) ||
                 relative.Equals("societies", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (!HttpMethods.IsPost(method))
                return false;

            return relative.Equals("auth/resident/otp/request", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/resident/otp/verify", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/resident/logout", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/staff/login", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/platform/login", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/platform/mfa/verify", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/platform/password/forgot", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/platform/password/reset", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("auth/platform/username/forgot", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("residents/addresident", StringComparison.OrdinalIgnoreCase)
                || relative.Equals("webhooks/fast2sms", StringComparison.OrdinalIgnoreCase);
        }

        private static string Normalize(PathString path)
        {
            var value = path.Value ?? string.Empty;
            if (value.Length > 1)
                value = value.TrimEnd('/');
            return value;
        }

        private static bool TryGetApiRelativePath(string path, out string relative)
        {
            relative = string.Empty;
            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 ||
                !parts[0].Equals("api", StringComparison.OrdinalIgnoreCase) ||
                parts[1].Length < 2 ||
                (parts[1][0] != 'v' && parts[1][0] != 'V') ||
                !int.TryParse(parts[1].AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                return false;
            }

            relative = string.Join('/', parts.Skip(2));
            return relative.Length > 0;
        }
    }
}
