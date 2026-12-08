using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobiBoxLite.API.Configuration;
using MobiBoxLite.Application.Contracts;
using MobiBoxLite.Application.Interfaces;

namespace MobiBoxLite.API.Controllers;

[ApiController]
[Route("api/subscriptions")]
[Authorize(Policy = StaffAuthorization.CanViewSubscribers)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class SubscriptionsController(ISubscriptionManager manager, IAuthorizationService authorization,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<SubscriptionPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SubscriptionPageDto>> List(
        CancellationToken ct,
        [FromQuery] string? phone = null,
        [FromQuery] int? serviceId = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 8)
    {
        var query = new SubscriptionListQuery(phone, serviceId, status, page, pageSize);
        return Ok(await manager.ListAsync(query, ct));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<SubscriptionDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubscriptionDetailDto>> GetById([FromRoute] int id, CancellationToken ct)
    {
        var canUnsubscribe = (await authorization.AuthorizeAsync(User, StaffAuthorization.CanUnsubscribeSubscribers)).Succeeded;
        return Ok(await manager.GetByIdAsync(id, canUnsubscribe, ct));
    }

    [HttpPost("{id:int}/unsubscribe")]
    [Authorize(Policy = StaffAuthorization.CanUnsubscribeSubscribers)]
    [ProducesResponseType<SubscriptionDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SubscriptionDetailDto>> Unsubscribe(int id, [FromBody] UnsubscribeRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? requestId, CancellationToken ct)
    {
        if (requestId is null || requestId == Guid.Empty)
        {
            ModelState.AddModelError("Idempotency-Key", "Supply a UUID in Idempotency-Key.");
            return ValidationProblem(ModelState);
        }

        return Ok(await manager.UnsubscribeAsync(id, requestId.Value, currentUser.User.Id.ToString(), request, ct));
    }
}
