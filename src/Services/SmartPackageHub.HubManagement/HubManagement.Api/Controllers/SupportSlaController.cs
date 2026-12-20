using HubManagement.Application.Support.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    /// <summary>Published support SLA targets for residents and society onboarding.</summary>
    [ApiController]
    [Route("api/v{version:apiVersion}/support")]
    public sealed class SupportSlaController : ControllerBase
    {
        private readonly DataRightsOptions _rightsOptions;

        public SupportSlaController(IOptions<DataRightsOptions> rightsOptions)
        {
            ArgumentNullException.ThrowIfNull(rightsOptions);
            _rightsOptions = rightsOptions.Value;
        }

        [HttpGet("sla-targets")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(SupportSlaTargetsDto), StatusCodes.Status200OK)]
        public ActionResult<SupportSlaTargetsDto> GetTargets()
        {
            var fulfilDays = Math.Clamp(_rightsOptions.SlaDays <= 0 ? 30 : _rightsOptions.SlaDays, 1, 365);
            var acknowledgeDays = Math.Clamp(
                _rightsOptions.AcknowledgeBusinessDays <= 0 ? 2 : _rightsOptions.AcknowledgeBusinessDays,
                1,
                30);
            return Ok(new SupportSlaTargetsDto
            {
                RightsSlaDays = fulfilDays,
                RightsAcknowledgeBusinessDays = acknowledgeDays,
                RightsAcknowledge = $"{acknowledgeDays} business days",
                RightsFulfil = $"{fulfilDays} calendar days",
            });
        }
    }
}
