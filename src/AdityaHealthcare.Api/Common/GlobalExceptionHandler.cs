using AdityaHealthcare.Api.Web;
using AdityaHealthcare.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace AdityaHealthcare.Api.Common;

/// <summary>Turns every exception into one consistent error reply. Unexpected details go to the log only.</summary>
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, PageRenderer pages) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return true;

        var (status, message) = exception switch
        {
            NotFoundException e => (404, e.Message),
            ConflictException e => (409, e.Message),
            InvalidRequestException e => (400, e.Message),
            NotSignedInException e => (401, e.Message),
            GatewayException e => (502, e.Message),
            BadHttpRequestException e => (e.StatusCode, "The request could not be read."),
            DbUpdateException => (409, "This change conflicts with existing data. Please reload and try again."),
            _ => (500, "Something went wrong on our side. Please try again.")
        };
        if (exception is not AppException) logger.LogError(exception, "Request {Method} {Path} failed.", context.Request.Method, context.Request.Path);

        var result = context.Request.Path.StartsWithSegments("/api")
            ? Results.Problem(message, statusCode: status)
            : status == 404 ? pages.NotFound() : pages.Error(status);
        await result.ExecuteAsync(context);
        return true;
    }
}
