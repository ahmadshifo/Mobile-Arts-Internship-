using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using MobiBoxLite.Domain.Exceptions;

namespace MobiBoxLite.API.Configuration;

public sealed class ServiceExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        IResult? response = exception switch
        {
            ValidationException validation => Results.ValidationProblem(
                validation.Errors.GroupBy(error => error.PropertyName)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray())),
            NotFoundException missing => Results.Problem(
                statusCode: StatusCodes.Status404NotFound, detail: missing.Message),
            ConflictException conflict => Results.Problem(
                statusCode: StatusCodes.Status409Conflict, detail: conflict.Message),
            _ => null
        };

        if (response is null)
            return false;

        await response.ExecuteAsync(context);
        return true;
    }
}
