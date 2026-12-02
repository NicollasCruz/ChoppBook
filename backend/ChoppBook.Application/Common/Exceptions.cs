namespace ChoppBook.Application.Common;

public class NotFoundException(string message) : Exception(message);

public class ForbiddenException(string message = "Você não tem permissão para realizar esta ação.") : Exception(message);

public class ConflictException(string message) : Exception(message);

public class UnauthorizedException(string message) : Exception(message);

/// <summary>Erro de validação de entrada, com mensagens por campo.</summary>
public class ValidationException(string message, IDictionary<string, string[]>? errors = null) : Exception(message)
{
    public IDictionary<string, string[]> Errors { get; } = errors ?? new Dictionary<string, string[]>();
}
