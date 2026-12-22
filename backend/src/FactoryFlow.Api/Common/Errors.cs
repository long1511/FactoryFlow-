using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FactoryFlow.Api.Common;

/// <summary>A business rule was broken (not enough stock, invalid status change...).</summary>
public class DomainException(string message, int statusCode = StatusCodes.Status422UnprocessableEntity) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class NotFoundException(string message) : DomainException(message, StatusCodes.Status404NotFound);

/// <summary>Maps domain errors to RFC 7807 ProblemDetails; anything else stays a 500 without internals.</summary>
public class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException domain) return false;
        context.Response.StatusCode = domain.StatusCode;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = domain.StatusCode, Title = domain.Message },
        });
    }
}
