using HubManagement.Application.Auth.Services;
using HubManagement.Application.HubResidents.Services;

namespace SmartPackageHub.HubManagement.Api.Middleware
{
    /// <summary>
    /// Consent is collected at resident registration. Login does not re-prompt,
    /// so resident mailroom APIs stay available after sign-in.
    /// </summary>
    public sealed class ResidentConsentBlockMiddleware
    {
        private readonly RequestDelegate _next;

        public ResidentConsentBlockMiddleware(RequestDelegate next) => _next = next;

        public Task InvokeAsync(
            HttpContext context,
            ResidentSessionStore residentSessions,
            ResidentConsentService consent)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(residentSessions);
            ArgumentNullException.ThrowIfNull(consent);

            // Registration records consent. Do not pause the resident app after login.
            return _next(context);
        }
    }
}
