using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OjoVecino.Application.Common;

namespace OjoVecino.API.Infrastructure;

public sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public GlobalExceptionHandler(
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger,
        IOptions<JsonOptions> jsonOptions)
    {
        _environment = environment;
        _logger = logger;
        _jsonOptions = jsonOptions.Value.JsonSerializerOptions;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Solicitud HTTP inválida.")]
    private static partial void LogSolicitudInvalida(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Error no controlado procesando la solicitud.")]
    private static partial void LogErrorNoControlado(ILogger logger, Exception exception);

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        if (exception is ValidationException validationException)
        {
            await WriteValidationProblemAsync(httpContext, validationException, cancellationToken);
            return true;
        }

        if (exception is ApiException apiException)
        {
            await WriteProblemAsync(
                httpContext,
                apiException.StatusCode,
                apiException.Code,
                apiException.Message,
                cancellationToken: cancellationToken);
            return true;
        }

        if (exception is BadHttpRequestException badHttpRequestException)
        {
            await WriteProblemAsync(
                httpContext,
                StatusCodes.Status400BadRequest,
                ErrorCodes.SolicitudInvalida,
                "La solicitud no tiene un formato válido.",
                cancellationToken: cancellationToken);

            LogSolicitudInvalida(_logger, badHttpRequestException);
            return true;
        }

        LogErrorNoControlado(_logger, exception);

        var detail = _environment.IsDevelopment()
            ? exception.Message
            : "Ocurrió un error inesperado.";

        await WriteProblemAsync(
            httpContext,
            StatusCodes.Status500InternalServerError,
            ErrorCodes.ErrorInterno,
            detail,
            cancellationToken: cancellationToken);

        return true;
    }

    private async Task WriteValidationProblemAsync(
        HttpContext httpContext,
        ValidationException exception,
        CancellationToken cancellationToken)
    {
        var errors = exception.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(
                group => ToCamelCase(group.Key),
                group => group.Select(error => error.ErrorMessage).Distinct().ToArray());

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Error de validación.",
            Detail = "Uno o más campos no cumplen las reglas de validación.",
            Type = "https://httpstatuses.io/400",
            Instance = httpContext.Request.Path
        };

        problem.Extensions["code"] = ErrorCodes.Validacion;
        problem.Extensions["errors"] = errors;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, _jsonOptions, cancellationToken);
    }

    private async Task WriteProblemAsync(
        HttpContext httpContext,
        int statusCode,
        string code,
        string detail,
        CancellationToken cancellationToken)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = GetTitle(statusCode),
            Detail = detail,
            Type = $"https://httpstatuses.io/{statusCode}",
            Instance = httpContext.Request.Path
        };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, _jsonOptions, cancellationToken);
    }

    private static string GetTitle(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Solicitud inválida.",
        StatusCodes.Status401Unauthorized => "No autenticado.",
        StatusCodes.Status403Forbidden => "No autorizado.",
        StatusCodes.Status404NotFound => "Recurso no encontrado.",
        StatusCodes.Status409Conflict => "Conflicto.",
        StatusCodes.Status429TooManyRequests => "Demasiadas solicitudes.",
        StatusCodes.Status503ServiceUnavailable => "Servicio no disponible.",
        _ => "Error."
    };

    private static string ToCamelCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (value.Length == 1)
        {
            return value.ToLowerInvariant();
        }

        return char.ToLowerInvariant(value[0]) + value[1..];
    }
}
