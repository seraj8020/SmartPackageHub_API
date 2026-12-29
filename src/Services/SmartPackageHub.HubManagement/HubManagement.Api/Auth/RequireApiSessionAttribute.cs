using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartPackageHub.HubManagement.Api.Auth
{
    /// <summary>Closes a controller or action unless the caller has the required session kind.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class RequireApiSessionAttribute : Attribute, IAsyncActionFilter
    {
        /// <summary>Creates a session requirement.</summary>
        public RequireApiSessionAttribute(ApiSessionKind kind) => Kind = kind;

        /// <summary>Required session kind.</summary>
        public ApiSessionKind Kind { get; }

        /// <inheritdoc />
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            var denied = await ApiSessionAccess
                .AuthorizeAsync(context.HttpContext, Kind, context.HttpContext.RequestAborted)
                .ConfigureAwait(false);
            if (denied is not null)
            {
                context.Result = denied;
                return;
            }

            await next().ConfigureAwait(false);
        }
    }
}
