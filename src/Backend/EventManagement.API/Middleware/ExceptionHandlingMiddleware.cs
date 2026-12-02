using EventManagement.Application.Common.Exceptions;
using EventManagement.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Middleware;

/// <summary>
/// Translates application/domain exceptions into RFC 7807 ProblemDetails responses,
/// so controllers stay free of try/catch blocks and the SPA gets consistent errors.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            await HandleAsync(context, ex);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception ex)
    {
        ProblemDetails problem;

        switch (ex)
        {
            case RequestValidationException v:
                problem = new ValidationProblemDetails(v.Errors)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Validation failed",
                    Detail = v.Errors.Values.SelectMany(e => e).FirstOrDefault() ?? v.Message
                };
                break;
            case DomainException d:
                problem = Create(StatusCodes.Status400BadRequest, "Business rule violation", d.Message);
                break;
            case NotFoundException n:
                problem = Create(StatusCodes.Status404NotFound, "Not found", n.Message);
                break;
            case ForbiddenAccessException f:
                problem = Create(StatusCodes.Status403Forbidden, "Forbidden", f.Message);
                break;
            case AuthenticationFailedException a:
                problem = Create(StatusCodes.Status401Unauthorized, "Authentication failed", a.Message);
                break;
            case ConflictException c:
                problem = Create(StatusCodes.Status409Conflict, "Conflict", c.Message);
                break;
            case ConcurrencyConflictException cc:
                problem = Create(StatusCodes.Status409Conflict, "Concurrent update", cc.Message);
                break;
            case OperationCanceledException when context.RequestAborted.IsCancellationRequested:
                // Client went away - nothing useful to return.
                return;
            default:
                _logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
                problem = Create(
                    StatusCodes.Status500InternalServerError,
                    "Server error",
                    _env.IsDevelopment() ? ex.ToString() : "An unexpected error occurred.");
                break;
        }

        problem.Instance = context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;

        if (problem.Status < 500)
        {
            _logger.LogInformation("{Status} {Title}: {Detail}", problem.Status, problem.Title, problem.Detail);
        }

        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null, contentType: "application/problem+json");
    }

    private static ProblemDetails Create(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };
}
