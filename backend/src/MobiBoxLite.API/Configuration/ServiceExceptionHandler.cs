using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using MobiBoxLite.Domain.Exceptions;
using MobiBoxLite.Application.Services;

namespace MobiBoxLite.API.Configuration;

public sealed class ServiceExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is CheckoutException { RetryAfter: int seconds })
            context.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        IResult? response = exception switch
        {
            CheckoutException checkout => Results.Problem(statusCode: checkout.Status, detail: checkout.Message,
                extensions: new Dictionary<string, object?> { ["code"] = checkout.Code, ["attemptsRemaining"] = checkout.AttemptsRemaining }),
            ValidationException validation => Results.ValidationProblem(
                validation.Errors.GroupBy(error => error.PropertyName)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray())),
            StaffManagementForbiddenException forbidden => Results.Problem(
                statusCode: StatusCodes.Status403Forbidden, detail: forbidden.Message),
            NotFoundException missing => Results.Problem(
                statusCode: StatusCodes.Status404NotFound, detail: missing.Message),
            ConflictException conflict => Results.Problem(
                statusCode: StatusCodes.Status409Conflict, detail: conflict.Message),
            BillingUnavailableException unavailable => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable, detail: unavailable.Message),
            _ => null
        };

        if (response is null)
            return false;

        await response.ExecuteAsync(context);
        return true;
    }
}
