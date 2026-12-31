using Miarr.Bots;
using Miarr.Llm;
using Miarr.Telegram;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Miarr.Api;

/// <summary>Maps domain exceptions to meaningful HTTP status codes; the message is in Detail.</summary>
public sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? status = exception switch
        {
            BotNotConnectedException => StatusCodes.Status409Conflict,
            FloodWaitException => StatusCodes.Status429TooManyRequests,
            TelegramException => StatusCodes.Status502BadGateway,
            LlmException => StatusCodes.Status502BadGateway,
            _ => null,
        };
        if (status is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = status.Value;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Detail = exception.Message }, cancellationToken);
        return true;
    }
}
