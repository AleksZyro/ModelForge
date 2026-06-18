using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ModelForge.Api.Infrastructure;

public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string title, string detail, IDictionary<string, string[]>? errors = null)
        : base(detail)
    {
        StatusCode = statusCode;
        Title = title;
        Errors = errors;
    }

    public int StatusCode { get; }
    public string Title { get; }
    public IDictionary<string, string[]>? Errors { get; }
}

public sealed class RequestContextMiddleware(RequestDelegate next, ILogger<RequestContextMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
        context.Items["CorrelationId"] = correlationId;
        context.Response.Headers["X-Correlation-ID"] = correlationId;
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "same-origin";
        context.Response.Headers["X-Permitted-Cross-Domain-Policies"] = "none";
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; connect-src 'self' http: https: ws: wss:;";

        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = correlationId,
            ["Path"] = context.Request.Path.Value,
            ["Method"] = context.Request.Method
        });

        await next(context);
    }
}

public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IWebHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException apiException)
        {
            await WriteProblemAsync(context, apiException.StatusCode, apiException.Title, apiException.Message, apiException.Errors);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Database update failure");
            await WriteProblemAsync(context, StatusCodes.Status409Conflict, "Database conflict", "The requested operation conflicted with existing data.");
        }
        catch (TaskCanceledException exception) when (!context.RequestAborted.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Request timed out");
            await WriteProblemAsync(context, StatusCodes.Status504GatewayTimeout, "Request timed out", "The request exceeded the configured timeout.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unhandled exception");
            var detail = environment.IsDevelopment() ? exception.ToString() : "An internal server error occurred.";
            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError, "Internal server error", detail);
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string title, string detail, IDictionary<string, string[]>? errors = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        problemDetails.Extensions["correlationId"] = context.Items["CorrelationId"]?.ToString();
        if (errors is not null)
        {
            problemDetails.Extensions["errors"] = errors;
        }

        await context.Response.WriteAsync(JsonSerializer.Serialize(problemDetails, JsonDefaults.Options));
    }
}

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };
}

public static class HttpContextExtensions
{
    public static Guid GetRequiredUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return Guid.TryParse(raw, out var userId)
            ? userId
            : throw new ApiException(StatusCodes.Status401Unauthorized, "Unauthorized", "The current request is not authenticated.");
    }

    public static string GetCorrelationId(this HttpContext context)
    {
        return context.Items["CorrelationId"]?.ToString() ?? Guid.NewGuid().ToString("N");
    }

    public static string? GetClientIp(this HttpContext context)
    {
        return context.Connection.RemoteIpAddress switch
        {
            null => null,
            IPAddress address => address.MapToIPv6().ToString()
        };
    }
}

public static class JsonColumn
{
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, JsonDefaults.Options);

    public static IReadOnlyCollection<string> DeserializeStringArray(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<string>>(value, JsonDefaults.Options) ?? [];
    }

    public static T? Deserialize<T>(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(value, JsonDefaults.Options);
    }
}
