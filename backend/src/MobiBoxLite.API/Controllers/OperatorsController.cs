using Microsoft.AspNetCore.Mvc;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Mapping;

namespace MobiBoxLite.API.Controllers;

[ApiController]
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
