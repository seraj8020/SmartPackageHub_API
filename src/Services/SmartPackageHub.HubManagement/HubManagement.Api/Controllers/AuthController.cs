using HubManagement.Application.Auth.Commands;
using HubManagement.Application.Auth.DTOs;
using HubManagement.Application.Auth.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/auth")]
    public sealed class AuthController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly StaffSessionStore _staffSessions;

        public AuthController(IMediator mediator, StaffSessionStore staffSessions)
        {
            _mediator = mediator;
            _staffSessions = staffSessions;
        }

        /// <summary>
        /// Resident login step 1: look up Residents by mobile and issue a short-lived OTP.
        /// In Development the OTP is returned in the response for local testing.
        /// </summary>
        [HttpPost("resident/otp/request")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> RequestResidentOtp(
            [FromBody] RequestResidentLoginOtpRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new RequestResidentLoginOtpCommand(request.PhoneNumber), cancellationToken)
                .ConfigureAwait(false);

            if (result.NotFound)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                result.ResidentId,
                result.Otp,
                Message = result.Message
            });
        }

        /// <summary>
        /// Resident login step 2: verify OTP and return opaque session token + resident id.
        /// </summary>
        [HttpPost("resident/otp/verify")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> VerifyResidentOtp(
            [FromBody] VerifyResidentLoginOtpRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new VerifyResidentLoginOtpCommand(request.PhoneNumber, request.Otp), cancellationToken)
                .ConfigureAwait(false);

            if (result.NotFound)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                result.Token,
                result.ResidentId,
                result.SocietyId,
                result.FullName,
                result.PhoneNumber,
                result.TowerWing,
                result.FlatNumber,
                result.Role,
                result.ConsentRequired,
                Message = result.Message
            });
        }

        /// <summary>
        /// Resident sign-out: ends the server session for the bearer token. Idempotent.
        /// </summary>
        [HttpPost("resident/logout")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> LogoutResident(
            [FromServices] ResidentSessionStore residentSessions,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(residentSessions);
            var authorization = Request.Headers.Authorization.ToString();
            var token = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
            if (!string.IsNullOrWhiteSpace(token))
            {
                await residentSessions.RemoveSessionAsync(token, cancellationToken)
                    .ConfigureAwait(false);
            }

            return NoContent();
        }

        /// <summary>
        /// Staff / admin login with username + password. Returns user id and linked society ids.
        /// </summary>
        [HttpPost("staff/login")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult> StaffLogin(
            [FromBody] StaffLoginRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new StaffLoginCommand(request.Username, request.Password), cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded)
                return Unauthorized(new { Message = result.Message });

            return Ok(new
            {
                result.Token,
                result.UserId,
                result.Username,
                result.Role,
                SocietyIds = result.SocietyIds,
                result.PrimarySocietyId,
                Message = result.Message
            });
        }

        /// <summary>
        /// Lightweight staff session probe for mobile cold-start. Returns 401 when Redis session is gone.
        /// </summary>
        [HttpGet("staff/session")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult> GetStaffSession(CancellationToken cancellationToken)
        {
            var authorization = Request.Headers.Authorization.ToString();
            var token = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(token))
                return Unauthorized(new { Message = "Staff sign-in required." });

            var session = await _staffSessions
                .GetSessionAsync(token, cancellationToken)
                .ConfigureAwait(false);
            if (session is null)
                return Unauthorized(new { Message = "Staff sign-in required." });

            return Ok(new
            {
                userId = session.UserId,
                role = session.Role,
                societyIds = session.SocietyIds,
            });
        }

        /// <summary>
        /// Lightweight resident session probe for mobile cold-start.
        /// Returns 401 when Redis session is gone or soft-erased (revoked).
        /// </summary>
        [HttpGet("resident/session")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult> GetResidentSessionProbe(
            [FromServices] ResidentSessionStore residentSessions,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(residentSessions);
            var authorization = Request.Headers.Authorization.ToString();
            var token = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(token))
                return Unauthorized(new { Message = "Resident sign-in required." });

            var session = await residentSessions
                .GetSessionAsync(token, cancellationToken)
                .ConfigureAwait(false);
            if (session is null)
                return Unauthorized(new { Message = "Resident sign-in required." });

            return Ok(new { residentId = session.ResidentId });
        }

        /// <summary>
        /// Admin login (platform or society): username/password. On success, issues an access token.
        /// </summary>
        [HttpPost("platform/login")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> PlatformAdminLogin(
            [FromBody] PlatformAdminLoginRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new PlatformAdminLoginCommand(request.Username, request.Password), cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded)
            {
                if (string.Equals(result.Role, "Staff", StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        Message = result.Message,
                        Code = "StaffAdminPortalDenied",
                        Role = result.Role
                    });
                }

                return Unauthorized(new { Message = result.Message });
            }

            return Ok(new
            {
                result.MfaRequired,
                result.MfaToken,
                result.AccessToken,
                result.EmailHint,
                result.DevelopmentCode,
                result.Role,
                result.Username,
                SocietyIds = result.SocietyIds ?? Array.Empty<Guid>(),
                Message = result.Message
            });
        }

        /// <summary>
        /// Platform Admin MFA verify (legacy / optional). Prefer password login which issues AccessToken directly.
        /// </summary>
        [HttpPost("platform/mfa/verify")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> VerifyPlatformAdminMfa(
            [FromBody] VerifyPlatformAdminMfaRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new VerifyPlatformAdminMfaCommand(request.MfaToken, request.Code), cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                result.AccessToken,
                result.EmailHint,
                result.Role,
                result.Username,
                SocietyIds = result.SocietyIds ?? Array.Empty<Guid>(),
                Message = result.Message
            });
        }

        /// <summary>
        /// Admin change password (requires Bearer access token from login).
        /// </summary>
        [HttpPost("platform/password/change")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult> ChangePlatformAdminPassword(
            [FromBody] ChangePlatformAdminPasswordRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var auth = Request.Headers.Authorization.ToString();
            var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth["Bearer ".Length..].Trim()
                : null;

            var result = await _mediator
                .Send(
                    new ChangePlatformAdminPasswordCommand(token, request.CurrentPassword, request.NewPassword),
                    cancellationToken)
                .ConfigureAwait(false);

            if (result.Unauthorized)
                return Unauthorized(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new { Message = result.Message });
        }

        /// <summary>
        /// Platform Admin forgot password step 1: send email reset code.
        /// </summary>
        [HttpPost("platform/password/forgot")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> ForgotPlatformAdminPassword(
            [FromBody] ForgotPlatformAdminPasswordRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new ForgotPlatformAdminPasswordCommand(request.UsernameOrEmail), cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                result.ResetToken,
                result.EmailHint,
                result.DevelopmentCode,
                Message = result.Message
            });
        }

        /// <summary>
        /// Platform Admin forgot password step 2: verify email code and set new password.
        /// </summary>
        [HttpPost("platform/password/reset")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> ResetPlatformAdminPassword(
            [FromBody] ResetPlatformAdminPasswordRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(
                    new ResetPlatformAdminPasswordCommand(request.ResetToken, request.Code, request.NewPassword),
                    cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new { Message = result.Message });
        }

        /// <summary>
        /// Platform Admin forgot username: email the username to the registered address.
        /// </summary>
        [HttpPost("platform/username/forgot")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> ForgotPlatformAdminUsername(
            [FromBody] ForgotPlatformAdminUsernameRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator
                .Send(new ForgotPlatformAdminUsernameCommand(request.Email), cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                result.Username,
                result.EmailHint,
                Message = result.Message
            });
        }
    }
}
