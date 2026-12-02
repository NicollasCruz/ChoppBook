using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ChoppBook.Application.Services;

public class BookService(IAppDbContext db, IBookCatalogClient catalogClient, ILogger<BookService> logger)
{
    public async Task<PagedResult<BookDto>> ListAsync(string? query, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var books = db.Books.AsNoTracking();
        var normalized = BookNormalizer.NormalizeText(query);
        if (normalized.Length > 0)
            books = books.Where(b => b.NormalizedTitle.Contains(normalized) || b.NormalizedAuthor.Contains(normalized));

        var total = await books.CountAsync(ct);
        var items = await books.OrderBy(b => b.Title)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<BookDto>(items.Select(b => b.ToDto()).ToList(), page, pageSize, total);
    }

    public async Task<BookDto> GetAsync(Guid id, CancellationToken ct)
    {
        var book = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct)
                   ?? throw new NotFoundException("Livro não encontrado.");
        return book.ToDto();
    }

    /// <summary>Pesquisa no catálogo do clube e em catálogos externos para preenchimento automático.</summary>
    public async Task<IReadOnlyList<BookSearchResultDto>> SearchAsync(string query, CancellationToken ct)
    {
        var normalized = BookNormalizer.NormalizeText(query);
        if (normalized.Length < 2) return [];

        var isbnQuery = BookNormalizer.NormalizeIsbn(query);
        var local = await db.Books.AsNoTracking()
            .Where(b => b.NormalizedTitle.Contains(normalized) || b.NormalizedAuthor.Contains(normalized) ||
                        (isbnQuery != null && b.ISBN == isbnQuery))
            .OrderBy(b => b.Title)
            .Take(5)
            .ToListAsync(ct);

        var results = local
            .Select(b => new BookSearchResultDto("catalog", b.Id, null, b.Title, b.Author, b.ISBN, b.PageCount,
                b.CoverImageUrl, b.Synopsis))
            .ToList();

        IReadOnlyList<ExternalBook> external = [];
        try
        {
            external = await catalogClient.SearchAsync(query.Trim(), 12, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Falha ao consultar o catálogo externo de livros.");
        }

        var knownKeys = local.Select(b => (b.NormalizedTitle, b.NormalizedAuthor)).ToHashSet();
        var knownIsbns = local.Where(b => b.ISBN != null).Select(b => b.ISBN!).ToHashSet();

        foreach (var e in external)
        {
            var key = (BookNormalizer.NormalizeText(e.Title), BookNormalizer.NormalizeText(e.Author));
            var isbn = BookNormalizer.NormalizeIsbn(e.Isbn);
            if (knownKeys.Contains(key) || (isbn is not null && knownIsbns.Contains(isbn))) continue;
            knownKeys.Add(key);

            results.Add(new BookSearchResultDto(e.Source, null, e.ExternalId, e.Title, e.Author, isbn, e.PageCount,
                e.CoverImageUrl, e.Synopsis));
        }

        return results;
    }

    /// <summary>
    /// Encontra o livro no catálogo (por ISBN ou por título + autor normalizados) ou cria um novo.
    /// É isso que consolida indicações iguais de participantes diferentes em uma única opção.
    /// </summary>
    public async Task<Book> ResolveAsync(NominationItemRequest item, DateTime now, CancellationToken ct)
    {
        if (item.BookId is { } bookId)
        {
            return await db.Books.FirstOrDefaultAsync(b => b.Id == bookId, ct)
                   ?? throw new NotFoundException("Livro não encontrado no catálogo.");
        }

        if (string.IsNullOrWhiteSpace(item.Title))
            throw new ValidationException("Informe o título de cada livro indicado.");
        if (string.IsNullOrWhiteSpace(item.Author))
            throw new ValidationException($"Informe o autor de \"{item.Title.Trim()}\".");
        if (item.PageCount is null or < 1)
            throw new ValidationException($"Informe a quantidade de páginas de \"{item.Title.Trim()}\".");

        var isbn = BookNormalizer.NormalizeIsbn(item.Isbn);
        if (isbn is not null && !BookNormalizer.IsValidIsbn(isbn))
            throw new ValidationException($"O ISBN de \"{item.Title.Trim()}\" é inválido (use 10 ou 13 dígitos).");
        if (!string.IsNullOrWhiteSpace(item.CoverImageUrl) && !UserService.IsAllowedImageUrl(item.CoverImageUrl.Trim()))
            throw new ValidationException("A URL da capa deve começar com http:// ou https://.");

        var title = BookNormalizer.NormalizeText(item.Title);
        var author = BookNormalizer.NormalizeText(item.Author);

        var existing =
            db.Books.Local.FirstOrDefault(b =>
                (isbn != null && b.ISBN == isbn) || (b.NormalizedTitle == title && b.NormalizedAuthor == author))
            ?? (isbn is null ? null : await db.Books.FirstOrDefaultAsync(b => b.ISBN == isbn, ct))
            ?? await db.Books.FirstOrDefaultAsync(b => b.NormalizedTitle == title && b.NormalizedAuthor == author, ct);

        if (existing is not null)
        {
            // Não sobrescreve um ISBN diferente (o índice é único); apenas completa dados ausentes.
            var isbnInUse = isbn is not null && existing.ISBN is null &&
                            await db.Books.AnyAsync(b => b.ISBN == isbn && b.Id != existing.Id, ct);
            existing.FillMissing(isbnInUse ? null : isbn, item.CoverImageUrl, item.Synopsis);
            return existing;
        }

        var book = Book.Create(item.Title, item.Author, item.PageCount.Value, isbn, item.CoverImageUrl, item.Synopsis, now);
        db.Books.Add(book);
        return book;
    }
}
