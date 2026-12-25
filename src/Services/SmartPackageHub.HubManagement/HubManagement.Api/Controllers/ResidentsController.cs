using HubManagement.Application.HubResidents.Commands;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Queries;
using HubManagement.Application.Auth.Services;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SmartPackageHub.Infrastructures.ActionResults;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [Route("api/v{version:apiVersion}/residents")]
    [ApiController]
    public class ResidentsController : ControllerBase
    {
        private static readonly Action<ILogger, Guid, Exception?> LogDueRemindersFailed =
            LoggerMessage.Define<Guid>(
                LogLevel.Error,
                new EventId(1, nameof(ResidentsController)),
                "Loading collection reminders failed for resident {ResidentId}");

        private static readonly Action<ILogger, Guid, Exception?> LogDismissRemindersFailed =
            LoggerMessage.Define<Guid>(
                LogLevel.Error,
                new EventId(2, nameof(ResidentsController)),
                "Saving collection reminder dismissal failed for resident {ResidentId}");

        private static readonly Action<ILogger, Guid, Exception?> LogLegacyResidentSession =
            LoggerMessage.Define<Guid>(
                LogLevel.Warning,
                new EventId(3, nameof(ResidentsController)),
                "Resident {ResidentId} used a token with no stored session; accepted as a legacy session");

        private static readonly Action<ILogger, Guid, Exception?> LogResidentSessionLookupFailed =
            LoggerMessage.Define<Guid>(
                LogLevel.Warning,
                new EventId(4, nameof(ResidentsController)),
                "Resident session lookup failed for resident {ResidentId}");

        readonly IMediator _mediator;
        readonly ResidentSessionStore _residentSessions;
        readonly AuthOptions _authOptions;
        readonly ILogger<ResidentsController> _logger;

        public ResidentsController(
            IMediator mediator,
            ResidentSessionStore residentSessions,
            IOptions<AuthOptions> authOptions,
            ILogger<ResidentsController> logger)
        {
            ArgumentNullException.ThrowIfNull(authOptions);
            _mediator = mediator;
            _residentSessions = residentSessions;
            _authOptions = authOptions.Value;
            _logger = logger;
        }

        [HttpPost("addresident")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult> AddResident([FromBody] AddResidentCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            var result = await _mediator.Send(command).ConfigureAwait(false);
            if (result.Conflict)
                return Conflict(new { Message = result.Message });
            if (!result.Succeeded || result.Id is null)
                return BadRequest(new { Message = result.Message });

            // Single "id" only — camelCase JSON would collide if both id and Id were returned.
            return Ok(new { id = result.Id.Value, message = result.Message });
        }

        [HttpGet("getresidentbyid/{residentid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [Authorize(Roles = "Staff")]
        [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Envelope), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Envelope), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetResidentById(Guid residentid)
        {
            var result = await _mediator.Send(new GetResidentByIdQuery(residentid)).ConfigureAwait(false);
            return Ok(result);
        }

        [HttpGet("{id:guid}/profile")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentProfileDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetResidentProfile(Guid id, CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var profile = await _mediator.Send(new GetResidentProfileQuery(id), cancellationToken)
                .ConfigureAwait(false);
            if (profile is null)
                return NotFound();

            return Ok(profile);
        }

        /// <summary>
        /// Whether this resident must accept the current privacy notice (missing or outdated ConsentLog).
        /// </summary>
        [HttpGet("{id:guid}/consent-status")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentConsentStatusDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetConsentStatus(Guid id, CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var status = await _mediator
                .Send(new GetResidentConsentStatusQuery(id), cancellationToken)
                .ConfigureAwait(false);
            if (status is null)
                return NotFound();

            return Ok(status);
        }

        /// <summary>
        /// Record informed consent: first mobile use after admin import, settings update, or withdraw.
        /// </summary>
        [HttpPost("{id:guid}/consent")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentConsentStatusDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> SaveConsent(
            Guid id,
            [FromBody] ResidentConsentAcceptanceDto consent,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(consent);
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var result = await _mediator
                .Send(new SaveResidentConsentCommand(id, consent), cancellationToken)
                .ConfigureAwait(false);
            if (!result.Succeeded || result.Status is null)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Status);
        }

        /// <summary>
        /// List data-rights requests for this resident (Access | Correction | Erasure).
        /// </summary>
        [HttpGet("{id:guid}/data-rights-requests")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<DataSubjectRightsRequestDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> ListDataRightsRequests(Guid id, CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var items = await _mediator
                .Send(new ListMyDataRightsRequestsQuery(id), cancellationToken)
                .ConfigureAwait(false);
            return Ok(items);
        }

        /// <summary>
        /// Raise a data-rights request: Access | Correction | Erasure.
        /// </summary>
        [HttpPost("{id:guid}/data-rights-requests")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectRightsRequestDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> CreateDataRightsRequest(
            Guid id,
            [FromBody] CreateDataRightsRequestDto body,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(body);
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var result = await _mediator
                .Send(new CreateDataRightsRequestCommand(id, body, ReadBearerToken()), cancellationToken)
                .ConfigureAwait(false);
            if (!result.Succeeded || result.Request is null)
                return BadRequest(new { Message = result.Message, request = result.Request });

            return Ok(result.Request);
        }

        /// <summary>
        /// Resident applies their correction request (verified profile update) and closes it.
        /// </summary>
        [HttpPost("{id:guid}/data-rights-requests/{requestId:guid}/apply-correction")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectRightsRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> ApplyMyCorrection(
            Guid id,
            Guid requestId,
            [FromBody] DecideDataRightsRequestDto? body,
            CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var result = await _mediator
                .Send(
                    new ApplyMyCorrectionCommand(
                        id,
                        requestId,
                        body?.FullName,
                        body?.PhoneNumber,
                        body?.TowerWing,
                        body?.FlatNumber),
                    cancellationToken)
                .ConfigureAwait(false);
            if (result.NotFound)
                return NotFound(new { Message = result.Message });
            if (result.Forbidden)
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
            if (!result.Succeeded || result.Request is null)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Request);
        }

        /// <summary>
        /// Current erase / data-rights request for this resident (if any).
        /// </summary>
        [HttpGet("{id:guid}/erasure-requests/current")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectErasureRequestDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetCurrentErasureRequest(Guid id, CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var current = await _mediator
                .Send(new GetMyErasureRequestQuery(id), cancellationToken)
                .ConfigureAwait(false);
            if (current is null)
                return NoContent();

            return Ok(current);
        }

        /// <summary>
        /// Resident-confirmed erase request. May await society approval or soft-erase immediately.
        /// </summary>
        [HttpPost("{id:guid}/erasure-requests")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectErasureRequestDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> CreateErasureRequest(
            Guid id,
            [FromBody] CreateErasureRequestDto body,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(body);
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var token = ReadBearerToken();
            var result = await _mediator
                .Send(new CreateErasureRequestCommand(id, body.Confirmed, token), cancellationToken)
                .ConfigureAwait(false);
            if (!result.Succeeded || result.Request is null)
                return BadRequest(new { Message = result.Message, request = result.Request });

            return Ok(result.Request);
        }

        [HttpGet("{id:guid}/packages")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(List<ResidentPackageDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetPackages(Guid id, CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            var packages = await _mediator.Send(new GetResidentPackagesQuery(id), cancellationToken)
                .ConfigureAwait(false);
            if (packages == null)
                return NotFound();

            return Ok(packages);
        }

        /// <summary>
        /// Packages due in the resident's current daily collection reminder (society reminder time + timezone).
        /// </summary>
        [HttpGet("{id:guid}/overdue-reminders")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentDueOverdueRemindersDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<ActionResult> GetDueOverdueReminders(
            Guid id,
            CancellationToken cancellationToken)
        {
            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            try
            {
                var due = await _mediator.Send(
                    new GetResidentDueOverdueRemindersQuery(id),
                    cancellationToken).ConfigureAwait(false);
                return Ok(due);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogDueRemindersFailed(_logger, id, ex);
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { Message = "Collection reminders are temporarily unavailable." });
            }
        }

        [HttpPost("{id:guid}/overdue-reminder-dismissals")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<ResidentOverdueReminderDismissalDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> SaveOverdueReminderDismissals(
            Guid id,
            [FromBody] SaveResidentOverdueReminderDismissalsRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.PackageIds is null || request.PackageIds.Count > 500)
                return BadRequest(new { Message = "No more than 500 packages can be dismissed at once." });

            var (authorized, error) = await TryGetResidentSessionAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (!authorized)
                return error!;

            try
            {
                var dismissals = await _mediator.Send(
                    new SaveResidentOverdueReminderDismissalsCommand(id, request.PackageIds),
                    cancellationToken).ConfigureAwait(false);
                return Ok(dismissals);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogDismissRemindersFailed(_logger, id, ex);
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { Message = "Collection reminder could not be saved." });
            }
        }

        /// <summary>
        /// Package detail for the owning resident.
        /// Section 1: <c>hubArrivalPhoto</c> when an arrival/parcel photo was captured at intake.
        /// Section 2: <c>hubIntakeNote</c> when intake damage exists (note + damage photo).
        /// Section 3: <c>yourReturnRequest</c> when a return request exists.
        /// Sections are independent and never share photo payloads.
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentPackageDetailDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetPackageDetail(Guid id, Guid packageId)
        {
            var detail = await _mediator.Send(new GetResidentPackageDetailQuery(id, packageId)).ConfigureAwait(false);
            if (detail is null)
                return NotFound();

            return Ok(detail);
        }

        /// <summary>
        /// Owner-scoped "Your return request" only — use to refresh return section without reloading full package detail.
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/return")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentReturnRequestDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetPackageReturn(Guid id, Guid packageId)
        {
            var result = await _mediator.Send(new GetResidentPackageReturnQuery(id, packageId)).ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return Ok(result);
        }

        /// <summary>
        /// Lightweight refresh of the arrival photo URL after a signed URL expires.
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/arrival-photo-url")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ArrivalPhotoUrlDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetArrivalPhotoUrl(Guid id, Guid packageId)
        {
            var result = await _mediator.Send(new GetResidentArrivalPhotoUrlQuery(id, packageId)).ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return Ok(result);
        }

        /// <summary>
        /// Authenticated stream of the arrival photo (local/dev, or when signed URLs are unavailable).
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/arrival-photo")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetArrivalPhoto(Guid id, Guid packageId)
        {
            var result = await _mediator.Send(new GetResidentArrivalPhotoBytesQuery(id, packageId)).ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return File(result.Content.ToArray(), result.ContentType);
        }

        /// <summary>
        /// Lightweight refresh of the damage photo URL after a signed URL expires — avoids reloading full package detail.
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/damage-photo-url")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DamagePhotoUrlDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetDamagePhotoUrl(Guid id, Guid packageId)
        {
            var result = await _mediator.Send(new GetResidentDamagePhotoUrlQuery(id, packageId)).ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return Ok(result);
        }

        /// <summary>
        /// Authenticated stream of the damage photo (local/dev, or when signed URLs are unavailable).
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/damage-photo")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetDamagePhoto(Guid id, Guid packageId)
        {
            var result = await _mediator.Send(new GetResidentDamagePhotoBytesQuery(id, packageId)).ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return File(result.Content.ToArray(), result.ContentType);
        }

        /// <summary>
        /// Refresh a single return-request photo URL after signed URL expiry.
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/return-photos/{photoId:guid}/url")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ReturnPhotoUrlDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetReturnPhotoUrl(Guid id, Guid packageId, Guid photoId)
        {
            var result = await _mediator.Send(new GetResidentReturnPhotoUrlQuery(id, packageId, photoId))
                .ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return Ok(result);
        }

        /// <summary>
        /// Authenticated stream of a resident return photo (local/dev, or when signed URLs are unavailable).
        /// </summary>
        [HttpGet("{id:guid}/packages/{packageId:guid}/return-photos/{photoId:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetReturnPhoto(Guid id, Guid packageId, Guid photoId)
        {
            var result = await _mediator.Send(new GetResidentReturnPhotoBytesQuery(id, packageId, photoId))
                .ConfigureAwait(false);
            if (result is null)
                return NotFound();

            return File(result.Content.ToArray(), result.ContentType);
        }

        [HttpPost("{id:guid}/otp")]
        [MapToApiVersion(ApiVersions.V2)]
        [EnableRateLimiting("otp-sms")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<ActionResult> RequestOtp(Guid id, [FromBody] RequestOtpBody? body, CancellationToken cancellationToken)
        {
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
            var result = await _mediator.Send(
                new RequestResidentOtpCommand(id, clientIp, body?.RecaptchaToken),
                cancellationToken).ConfigureAwait(false);

            if (!result.ResidentFound)
                return NotFound();
            if (result.Otp == null)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                Id = result.ResidentId,
                Otp = result.Otp,
                Message = result.Message,
                SmsQueued = result.SmsQueued
            });
        }

        [HttpPost("{id:guid}/verify-otp")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> VerifyOtp(Guid id, [FromBody] VerifyOtpRequest request)
        {
            var result = await _mediator.Send(new VerifyResidentOtpCommand(id, request?.Code ?? string.Empty)).ConfigureAwait(false);
            if (!result.ResidentFound)
                return NotFound();
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new { Message = result.Message });
        }

        [HttpGet("{id:guid}/history")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(List<DeliveryHistoryDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetHistory(
            Guid id,
            [FromQuery] DateOnly? fromDate = null,
            [FromQuery] DateOnly? toDate = null)
        {
            if (fromDate is DateOnly from && toDate is DateOnly to && from > to)
            {
                return BadRequest(new { Message = "fromDate cannot be after toDate." });
            }

            var history = await _mediator.Send(
                new GetResidentDeliveryHistoryQuery(id, fromDate, toDate)).ConfigureAwait(false);
            if (history == null)
                return NotFound();

            return Ok(history);
        }

        [HttpGet("{id:guid}/vacationhold")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(VacationHoldDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetResidentVacationHold([FromRoute] Guid id)
        {
            var result = await _mediator.Send(new GetResidentVacationHoldQuery(id)).ConfigureAwait(false);
            if (!result.ResidentFound)
                return NotFound();
            if (result.Hold is null)
                return NoContent();

            return Ok(result.Hold);
        }

        [HttpPost("{id:guid}/vacationhold")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> SaveResidentVacationHold([FromRoute] Guid id, [FromBody] VacationHoldRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            try
            {
                var result = await _mediator.Send(
                    new SaveResidentVacationHoldCommand(
                        request.SocietyId,
                        id,
                        request.StartDate,
                        request.EndDate,
                        true)).ConfigureAwait(false);
                return Ok(new { result });
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("{id:guid}/vacationhold/cancel")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> CancelResidentVacationHold([FromRoute] Guid id)
        {
            try
            {
                var result = await _mediator.Send(new CancelResidentVacationHoldCommand(id)).ConfigureAwait(false);
                return Ok(new { result });
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpGet("{id:guid}/packages/{packageId:guid}/authorized-collector")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(AuthorizedCollectorDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetAuthorizedCollector(Guid id, Guid packageId)
        {
            var detail = await _mediator.Send(new GetResidentPackageDetailQuery(id, packageId))
                .ConfigureAwait(false);
            if (detail is null)
                return NotFound();
            if (detail.AuthorizedCollector is null)
                return NoContent();

            return Ok(detail.AuthorizedCollector);
        }

        [HttpPost("{id:guid}/packages/{packageId:guid}/authorized-collector")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> AuthorizeCollector(
            Guid id,
            Guid packageId,
            [FromBody] AuthorizeCollectorRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            try
            {
                var result = await _mediator.Send(new AuthorizePackageCollectorCommand(
                        id,
                        packageId,
                        request.CollectorName,
                        request.CollectorPhone,
                        request.Note,
                        request.ExpiresAtUtc))
                    .ConfigureAwait(false);
                return Ok(new { id = result });
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("{id:guid}/packages/{packageId:guid}/authorized-collector/revoke")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> RevokeAuthorizedCollector(Guid id, Guid packageId)
        {
            try
            {
                var result = await _mediator.Send(new RevokePackageCollectorCommand(id, packageId))
                    .ConfigureAwait(false);
                return Ok(new { id = result });
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        private async Task<(bool Authorized, ActionResult? Error)> TryGetResidentSessionAsync(
            Guid residentId,
            CancellationToken cancellationToken)
        {
            var authorization = Request.Headers.Authorization.ToString();
            var token = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(token))
                return (false, Unauthorized(new { Message = "Resident sign-in required." }));

            ResidentSession? session;
            try
            {
                session = await _residentSessions.GetSessionAsync(token, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogResidentSessionLookupFailed(_logger, residentId, ex);
                return _authOptions.AllowLegacyResidentSessions
                    ? (true, null)
                    : (false, StatusCode(
                        StatusCodes.Status503ServiceUnavailable,
                        new { Message = "Resident sign-in could not be verified." }));
            }

            if (session is not null)
                return session.ResidentId == residentId
                    ? (true, null)
                    : (false, StatusCode(StatusCodes.Status403Forbidden, new { Message = "This session belongs to another resident." }));

            // Soft erase sets a revoke fence — do not recreate a legacy session for that resident.
            if (await _residentSessions.IsRevokedAsync(residentId, cancellationToken).ConfigureAwait(false))
                return (false, Unauthorized(new { Message = "This account was erased. Please sign in again." }));

            if (!_authOptions.AllowLegacyResidentSessions)
                return (false, Unauthorized(new { Message = "Resident sign-in required." }));

            LogLegacyResidentSession(_logger, residentId, null);
            try
            {
                await _residentSessions.SetSessionAsync(
                    token,
                    new ResidentSession(residentId),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogResidentSessionLookupFailed(_logger, residentId, ex);
            }

            return (true, null);
        }

        private string? ReadBearerToken()
        {
            var authorization = Request.Headers.Authorization.ToString();
            return authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
        }
    }
}
