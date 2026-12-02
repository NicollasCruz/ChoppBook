using System.Globalization;
using System.Text;

namespace ChoppBook.Domain.Services;

/// <summary>
/// Normalização usada para consolidar indicações do mesmo livro feitas por participantes diferentes.
/// </summary>
public static class BookNormalizer
{
    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;

            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
                lastWasSpace = false;
            }
            else if (!lastWasSpace && builder.Length > 0)
            {
                builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>Mantém apenas dígitos (e o "X" final do ISBN-10). Retorna null quando vazio.</summary>
    public static string? NormalizeIsbn(string? isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn)) return null;
        var chars = isbn.Trim().ToUpperInvariant().Where(c => char.IsDigit(c) || c == 'X').ToArray();
        return chars.Length == 0 ? null : new string(chars);
    }

    public static bool IsValidIsbn(string? normalizedIsbn) =>
        normalizedIsbn is { Length: 10 or 13 } &&
        normalizedIsbn[..^1].All(char.IsDigit) &&
        (char.IsDigit(normalizedIsbn[^1]) || (normalizedIsbn.Length == 10 && normalizedIsbn[^1] == 'X'));
}
