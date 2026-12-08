using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobiBoxLite.API.Configuration;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Mapping;

namespace MobiBoxLite.API.Controllers;

[ApiController]
[Authorize(Policy = StaffAuthorization.CanViewServices)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Route("api/operators")]
public sealed class OperatorsController(IOperatorRepository operators) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<OperatorDto[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OperatorDto[]>> List(CancellationToken ct)
    {
        var rows = await operators.ListAsync(ct);
        return Ok(rows.Select(op => op.ToDto()).ToArray());
    }
}
