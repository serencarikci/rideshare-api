using System.Diagnostics;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using RideShare.Domain.Exceptions;
using DomainValidationException = RideShare.Domain.Exceptions.ValidationException;

namespace RideShare.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await WriteProblemAsync(context, ex);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        var (status, title, detail, errors) = Map(exception);
        if (status >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception");
        }
        else
        {
            _logger.LogWarning(exception, "Handled exception {StatusCode}", status);
        }

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = _environment.IsDevelopment() || status < 500 ? detail : title,
            Type = $"https://httpstatuses.com/{status}",
            Instance = context.Request.Path
        };

        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
    }

    private static (int Status, string Title, string Detail, IDictionary<string, string[]>? Errors) Map(Exception exception) =>
        exception switch
        {
            FluentValidation.ValidationException fv => (
                StatusCodes.Status422UnprocessableEntity,
                "Validation failed",
                "One or more validation errors occurred.",
                fv.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())),
            DomainValidationException dv => (
                StatusCodes.Status422UnprocessableEntity,
                "Validation failed",
                dv.Message,
                dv.Errors.Count == 0 ? null : dv.Errors.ToDictionary(x => x.Key, x => x.Value)),
            NotFoundException nf => (StatusCodes.Status404NotFound, "Not Found", nf.Message, null),
            ForbiddenException fb => (StatusCodes.Status403Forbidden, "Forbidden", fb.Message, null),
            ConflictException cf => (StatusCodes.Status409Conflict, "Conflict", cf.Message, null),
            ConcurrencyException cc => (StatusCodes.Status409Conflict, "Concurrency conflict", cc.Message, null),
            UnauthorizedAccessException ua => (StatusCodes.Status401Unauthorized, "Unauthorized", ua.Message, null),
            BadHttpRequestException bad => (StatusCodes.Status400BadRequest, "Bad Request", bad.Message, null),
            _ => (StatusCodes.Status500InternalServerError, "Server error", exception.Message, null)
        };
}

public sealed class CorrelationIdMiddleware
{
    public const string HEADER_NAME = "X-Correlation-ID";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(HEADER_NAME, out var existing) && !string.IsNullOrWhiteSpace(existing)
            ? existing.ToString()
            : Guid.NewGuid().ToString("N");

        context.Response.Headers[HEADER_NAME] = correlationId;
        using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
        {
            await _next(context);
        }
    }
}
