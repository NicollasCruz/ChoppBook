using ChoppBook.Application.Common;
using ChoppBook.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ChoppBook.Api.Infrastructure;

/// <summary>Converte exceções da aplicação em respostas ProblemDetails com mensagens em português.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title, code, errors) = exception switch
        {
            DomainException e => (StatusCodes.Status422UnprocessableEntity, e.Message, e.Code, null),
            ValidationException e => (StatusCodes.Status400BadRequest, e.Message, "validation_error", e.Errors),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Message, "not_found", null),
            ForbiddenException e => (StatusCodes.Status403Forbidden, e.Message, "forbidden", null),
            UnauthorizedException e => (StatusCodes.Status401Unauthorized, e.Message, "unauthorized", null),
            ConflictException e => (StatusCodes.Status409Conflict, e.Message, "conflict", null),
            BadHttpRequestException e => (e.StatusCode, "Requisição inválida.", "bad_request", null),
            OperationCanceledException => (499, "Requisição cancelada.", "cancelled", (IDictionary<string, string[]>?)null),
            _ => (StatusCodes.Status500InternalServerError, "Ocorreu um erro inesperado. Tente novamente.", "internal_error", null)
        };

        if (status >= 500) logger.LogError(exception, "Erro não tratado.");

        context.Response.StatusCode = status;
        var details = new ProblemDetails { Status = status, Title = title };
        details.Extensions["code"] = code;
        if (errors is { Count: > 0 }) details.Extensions["errors"] = errors;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = details,
            Exception = exception
        });
    }
}
