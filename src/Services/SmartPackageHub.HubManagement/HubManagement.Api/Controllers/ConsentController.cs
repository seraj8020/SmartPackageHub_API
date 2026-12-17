using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/consent")]
    public sealed class ConsentController : ControllerBase
    {
        private readonly IMediator _mediator;

        public ConsentController(IMediator mediator) => _mediator = mediator;

        /// <summary>
        /// Current privacy notice / policy versions and hosted policy URL (public).
        /// </summary>
        [HttpGet("notice")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ConsentNoticeDto), StatusCodes.Status200OK)]
        public async Task<ActionResult<ConsentNoticeDto>> GetNotice(CancellationToken cancellationToken)
        {
            var notice = await _mediator
                .Send(new GetConsentNoticeQuery(), cancellationToken)
                .ConfigureAwait(false);
            return Ok(notice);
        }
    }
}
