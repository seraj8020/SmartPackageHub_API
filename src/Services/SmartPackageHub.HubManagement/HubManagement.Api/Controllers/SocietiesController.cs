using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.PackageHub.Commands;
using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.Societies.Commands;
using HubManagement.Application.Societies.DTOs;
using HubManagement.Application.Societies.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.HubManagement.Api.Auth;
using SmartPackageHub.Infrastructures.ActionResults;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/societies")]
    public class SocietiesController : ControllerBase
    {
        readonly IMediator _mediator;
        public SocietiesController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(List<SocietyDetailsDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetAll()
        {
            var societies = await _mediator.Send(new GetSocietiesQuery()).ConfigureAwait(false);
            return Ok(societies);
        }

        [HttpGet("getsocietybyid/{societyid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(typeof(SocietyDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Envelope), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Envelope), StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetSocietyById(Guid societyid)
        {
            var result = await _mediator.Send(new GetSocietyByIdQuery(societyid)).ConfigureAwait(false);
            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Any)]
        [ProducesResponseType(typeof(SocietyDetailsDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> Get(Guid id)
        {
            var society = await _mediator.Send(new GetSocietyBySocietyIdQuery(id)).ConfigureAwait(false);
            if (society == null)
                return NotFound();

            return Ok(society);
        }

        [HttpPost]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Admin)]
        [ProducesResponseType(typeof(SocietyDetailsDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult> Create([FromBody] CreateSocietyRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator.Send(new CreateSocietyCommand(request.Name, request.Address, request.ContactEmail, request.Phone)).ConfigureAwait(false);
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Society);
        }

        [HttpPut("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Admin)]
        [ProducesResponseType(typeof(SocietyDetailsDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> Update(Guid id, [FromBody] UpdateSocietyRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator.Send(new UpdateSocietyCommand(
                id,
                request.Name,
                request.Address,
                request.ContactEmail,
                request.Phone,
                request.DeliveredPackageRetentionMonths,
                request.DeliveredPackagePostRetentionAction)).ConfigureAwait(false);
            if (!result.Found)
                return NotFound();
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Society);
        }

        /// <summary>
        /// Society/DPA override for delivered-package retention (12–24 months) and post-retention action.
        /// </summary>
        [HttpPut("{id:guid}/retention-policy")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Admin)]
        [ProducesResponseType(typeof(SocietyDetailsDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> UpdateRetentionPolicy(
            Guid id,
            [FromBody] UpdateSocietyRetentionPolicyRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator.Send(new UpdateSocietyRetentionPolicyCommand(
                id,
                request.DeliveredPackageRetentionMonths,
                request.DeliveredPackagePostRetentionAction)).ConfigureAwait(false);
            if (!result.Found)
                return NotFound();
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Society);
        }

        [HttpDelete("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Admin)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> Delete(Guid id)
        {
            var result = await _mediator.Send(new DeleteSocietyCommand(id)).ConfigureAwait(false);
            if (!result.Found)
                return NotFound();

            return NoContent();
        }

        [HttpGet("{societyid:guid}/shelves")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(typeof(List<SocietyShelfDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetShelves(Guid societyid)
        {
            var shelves = await _mediator.Send(new GetShelvesBySocietyIdQuery(societyid)).ConfigureAwait(false);
            if (shelves == null)
                return NotFound();

            return Ok(shelves);
        }

        [HttpPost("{societyid:guid}/shelves")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Admin)]
        [ProducesResponseType(typeof(SocietyShelfDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> CreateShelf(Guid societyid, [FromBody] CreateShelfRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator.Send(new CreateShelfCommand(
                societyid,
                request.Code,
                request.TowerOrWing,
                request.IsColdStorage,
                request.Capacity,
                request.Zone,
                request.Aisle,
                request.Tier,
                request.IsReturnShelf)).ConfigureAwait(false);

            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Shelf);
        }

        [HttpPut("{societyid:guid}/shelves/{shelfid:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.Admin)]
        [ProducesResponseType(typeof(SocietyShelfDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> UpdateShelf(Guid societyid, Guid shelfid, [FromBody] UpdateShelfRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var result = await _mediator.Send(new UpdateShelfCommand(
                societyid,
                shelfid,
                request.Code,
                request.TowerOrWing,
                request.IsColdStorage,
                request.Capacity,
                request.Zone,
                request.Aisle,
                request.Tier,
                request.IsReturnShelf)).ConfigureAwait(false);

            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Shelf);
        }

        [HttpGet("{societyid:guid}/packages")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(typeof(List<ResidentPackageDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetIntakePackages(Guid societyid)
        {
            var packages = await _mediator.Send(new GetPackagesBySocietyIdQuery(societyid)).ConfigureAwait(false);
            if (packages == null)
                return NotFound();

            return Ok(packages);
        }

        [HttpGet("{societyid:guid}/shelf-inventory")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(typeof(List<ShelfInventoryDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetShelfInventory(
            Guid societyid,
            [FromQuery] bool includeDispatchedReserved = false)
        {
            var inventory = await _mediator
                .Send(new GetShelfInventoryQuery(societyid, includeDispatchedReserved))
                .ConfigureAwait(false);
            return inventory == null ? NotFound() : Ok(inventory);
        }

        [HttpPost("{societyid:guid}/tower-route/start")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> StartTowerRoute(
            Guid societyid,
            [FromBody] StartTowerRouteRequest? request)
        {
            var result = await _mediator.Send(
                new StartTowerRouteCommand(
                    societyid,
                    request?.TowerWing ?? string.Empty,
                    request?.Floor),
                HttpContext.RequestAborted).ConfigureAwait(false);

            if (!result.SocietyFound)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                message = result.Message,
                dispatchedCount = result.DispatchedCount,
                packageIds = result.PackageIds,
            });
        }

        /// <summary>
        /// Door-delivery waypoint: runner arrived at a tower (optional floor). Logs custody hops only.
        /// </summary>
        [HttpPost("{societyid:guid}/tower-route/arrived")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> MarkTowerFloorArrival(
            Guid societyid,
            [FromBody] MarkTowerFloorArrivalRequest? request)
        {
            var result = await _mediator.Send(
                new MarkTowerFloorArrivalCommand(
                    societyid,
                    request?.TowerWing ?? string.Empty,
                    request?.Floor),
                HttpContext.RequestAborted).ConfigureAwait(false);

            if (!result.SocietyFound)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(new
            {
                message = result.Message,
                loggedCount = result.LoggedCount,
                packageIds = result.PackageIds,
            });
        }

        [HttpGet("{societyid:guid}/dispatchedpackages")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(typeof(List<ResidentPackageDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetDispatchedPackages(Guid societyid)
        {
            var packages = await _mediator.Send(new DispatchedPackagesQuery(societyid)).ConfigureAwait(false);
            if (packages == null)
                return NotFound();

            return Ok(packages);
        }

        [HttpGet("{societyid:guid}/deliveredpackages")]
        [MapToApiVersion(ApiVersions.V2)]
        [RequireApiSession(ApiSessionKind.StaffOrAdmin)]
        [ProducesResponseType(typeof(List<ResidentPackageDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetDeliveredPackages(Guid societyid)
        {
            var packages = await _mediator.Send(new DeliveredPackagesQuery(societyid)).ConfigureAwait(false);
            if (packages == null)
                return NotFound();

            return Ok(packages);
        }
    }
}
