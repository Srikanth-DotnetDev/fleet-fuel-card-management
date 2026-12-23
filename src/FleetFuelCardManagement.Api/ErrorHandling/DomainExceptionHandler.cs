using FleetFuelCardManagement.Domain.Entities;
using Microsoft.AspNetCore.Diagnostics;

namespace FleetFuelCardManagement.Api.ErrorHandling;

/// <summary>Turns expected domain errors into RFC 7807 problem responses. Anything else stays a 500.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        int? status = exception switch
        {
            CardNotFoundException => StatusCodes.Status404NotFound,
            CardConflictException => StatusCodes.Status409Conflict,
            ArgumentException => StatusCodes.Status400BadRequest,
            _ => null
        };

        if (status is null)
        {
            return false;
        }

        context.Response.StatusCode = status.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = status, Detail = exception.Message }
        });
    }
}
