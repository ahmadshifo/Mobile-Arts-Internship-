using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobiBoxLite.API.Configuration;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;

namespace MobiBoxLite.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = StaffAuthorization.CanManageUsers)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class UsersController(IStaffUserService users, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<StaffUser[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StaffUser>>> List(CancellationToken ct) =>
        Ok(await users.ListAsync(ct));

    [HttpPost]
    [ProducesResponseType<StaffUser>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffUser>> Create(CreateUserRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await users.CreateAsync(request, ct));

    [HttpPut("{id:guid}/role")]
    [ProducesResponseType<StaffUser>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffUser>> UpdateRole(Guid id, UpdateUserRoleRequest request, CancellationToken ct) =>
        Ok(await users.UpdateRoleAsync(id, currentUser.User.Id, request, ct));

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<StaffUser>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffUser>> UpdateStatus(Guid id, UpdateUserStatusRequest request, CancellationToken ct) =>
        Ok(await users.UpdateStatusAsync(id, currentUser.User.Id, request, ct));
}
