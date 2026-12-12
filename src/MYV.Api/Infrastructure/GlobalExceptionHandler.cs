using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MYV.Entities;
using MYV.Services.Common;

namespace MYV.Api.Infrastructure;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, extensions) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Recurso no encontrado", null),
            ConflictException c => (StatusCodes.Status409Conflict, "Conflicto", c.Conflicts is { Count: > 0 } ? new Dictionary<string, object?> { ["conflicts"] = c.Conflicts } : null),
            BusinessRuleException => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio", null),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Prohibido", null),
            DomainException => (StatusCodes.Status409Conflict, "Conflicto de dominio", null),
            DbUpdateException => (StatusCodes.Status500InternalServerError, "Error interno", null),
            _ => (StatusCodes.Status500InternalServerError, "Error interno", null),
        };

        if (status >= 500)
            _logger.LogError(exception, "Error no controlado");

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            // No filtrar detalles de errores 500.
            Detail = status < 500 ? exception.Message : "Ocurrió un error inesperado.",
            Instance = context.Request.Path,
        };
        if (extensions is not null)
            foreach (var kv in extensions)
                problem.Extensions[kv.Key] = kv.Value;

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
