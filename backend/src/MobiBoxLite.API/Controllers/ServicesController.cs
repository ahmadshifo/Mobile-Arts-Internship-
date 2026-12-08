using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobiBoxLite.API.Configuration;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;

namespace MobiBoxLite.API.Controllers;

[ApiController]
[Authorize(Policy = StaffAuthorization.CanViewServices)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[Route("api/services")]
public sealed class ServicesController(IServiceManager manager) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<ServiceListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ServiceListItemDto>>> List(
        CancellationToken ct,
        [FromQuery] string? search = null,
        [FromQuery] int? operatorId = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = new ServiceListQuery(search, operatorId, status, page, pageSize);
        return Ok(await manager.ListAsync(query, ct));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ServiceDto>> GetById([FromRoute] int id, CancellationToken ct)
    {
        return Ok(await manager.GetByIdAsync(id, ct));
    }

    [HttpPost]
    [Authorize(Policy = StaffAuthorization.CanEditServices)]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ServiceDto>> Create(
        [FromBody] CreateServiceRequest request, CancellationToken ct)
    {
        var created = await manager.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = StaffAuthorization.CanEditServices)]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ServiceDto>> Update(
        [FromRoute] int id, [FromBody] UpdateServiceRequest request, CancellationToken ct)
    {
        return Ok(await manager.UpdateAsync(id, request, ct));
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = StaffAuthorization.CanEditServices)]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ServiceDto>> UpdateStatus(
        [FromRoute] int id, [FromBody] UpdateStatusRequest request, CancellationToken ct)
    {
        return Ok(await manager.UpdateStatusAsync(id, request, ct));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = StaffAuthorization.CanDeleteServices)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete([FromRoute] int id, CancellationToken ct)
    {
        await manager.DeleteAsync(id, ct);
        return NoContent();
    }
}
