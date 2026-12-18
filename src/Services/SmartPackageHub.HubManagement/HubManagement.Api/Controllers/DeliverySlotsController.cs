using HubManagement.Application.DeliverySlots.Commands;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [Route("api/v{version:apiVersion}/delivery-slots")]
    [ApiController]
    public class DeliverySlotsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public DeliverySlotsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("availability")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DeliverySlotAvailabilityDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> GetAvailability(
            [FromQuery] Guid societyId,
            [FromQuery] DateOnly? date,
            [FromQuery] Guid? packageId = null)
        {
            if (societyId == Guid.Empty)
                return BadRequest(new { Message = "societyId is required." });

            var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var result = await _mediator
                .Send(new GetDeliverySlotAvailabilityQuery(societyId, day, packageId))
                .ConfigureAwait(false);
            return Ok(result);
        }

        [HttpPost]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DeliverySlotDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult> Book([FromBody] BookDeliverySlotRequest request)
        {
            var result = await _mediator
                .Send(new BookDeliverySlotCommand(request ?? new BookDeliverySlotRequest()))
                .ConfigureAwait(false);

            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (result.Conflict)
                return Conflict(new { Message = result.Message, Slot = result.Slot });
            if (!result.Succeeded)
            {
                return BadRequest(new
                {
                    Message = result.Message,
                    RemainingRescheduleAttempts = result.RemainingRescheduleAttempts,
                    MaxRescheduleAttempts = result.MaxRescheduleAttempts,
                    ResidentBookingCount = result.ResidentBookingCount,
                });
            }

            if (result.Slot is null)
            {
                return Ok(new
                {
                    Message = result.Message,
                    PreferredDeliveryMethod = request?.PreferredDeliveryMethod ?? "CounterPickup",
                    RemainingRescheduleAttempts = result.RemainingRescheduleAttempts,
                    MaxRescheduleAttempts = result.MaxRescheduleAttempts,
                    ResidentBookingCount = result.ResidentBookingCount,
                });
            }

            return Ok(new
            {
                result.Slot.Id,
                result.Slot.SocietyId,
                result.Slot.ResidentId,
                result.Slot.PackageId,
                result.Slot.WindowStart,
                result.Slot.WindowEnd,
                result.Slot.Status,
                result.Slot.Notes,
                result.Slot.PkgNumber,
                result.Slot.Courier,
                Message = result.Message,
                RemainingRescheduleAttempts = result.RemainingRescheduleAttempts,
                MaxRescheduleAttempts = result.MaxRescheduleAttempts,
                ResidentBookingCount = result.ResidentBookingCount,
            });
        }
    }
}
