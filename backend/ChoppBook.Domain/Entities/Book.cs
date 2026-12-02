using ChoppBook.Domain.Services;

namespace ChoppBook.Domain.Entities;

/// <summary>Livro do catálogo do clube. Um mesmo livro pode ser indicado em várias seleções.</summary>
public class Book
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string? ISBN { get; set; }
    public int PageCount { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? Synopsis { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Título normalizado (sem acentos, minúsculo, sem pontuação) usado para consolidar duplicatas.</summary>
    public string NormalizedTitle { get; set; } = string.Empty;
    public string NormalizedAuthor { get; set; } = string.Empty;

    public static Book Create(string title, string author, int pageCount, string? isbn, string? coverImageUrl,
        string? synopsis, DateTime now)
    {
        var book = new Book
        {
            Id = Guid.NewGuid(),
            Title = title.Trim(),
            Author = author.Trim(),
            PageCount = pageCount,
            ISBN = BookNormalizer.NormalizeIsbn(isbn),
            CoverImageUrl = string.IsNullOrWhiteSpace(coverImageUrl) ? null : coverImageUrl.Trim(),
            Synopsis = string.IsNullOrWhiteSpace(synopsis) ? null : synopsis.Trim(),
            CreatedAt = now
        };
        book.NormalizedTitle = BookNormalizer.NormalizeText(book.Title);
        book.NormalizedAuthor = BookNormalizer.NormalizeText(book.Author);
        return book;
    }

    /// <summary>Completa dados opcionais ausentes sem sobrescrever informações já existentes.</summary>
    public void FillMissing(string? isbn, string? coverImageUrl, string? synopsis)
    {
        ISBN ??= BookNormalizer.NormalizeIsbn(isbn);
        if (string.IsNullOrWhiteSpace(CoverImageUrl) && !string.IsNullOrWhiteSpace(coverImageUrl))
            CoverImageUrl = coverImageUrl.Trim();
        if (string.IsNullOrWhiteSpace(Synopsis) && !string.IsNullOrWhiteSpace(synopsis))
            Synopsis = synopsis.Trim();
    }
}
