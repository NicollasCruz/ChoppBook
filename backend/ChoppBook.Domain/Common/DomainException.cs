namespace ChoppBook.Domain.Common;

/// <summary>
/// Violação de uma regra de negócio. A mensagem é exibida ao usuário (pt-BR).
/// </summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Fonte de aleatoriedade usada em sorteios (injetável para testes).</summary>
public interface IRandomSource
{
    /// <summary>Retorna um inteiro em [0, maxExclusive).</summary>
    int Next(int maxExclusive);
}
