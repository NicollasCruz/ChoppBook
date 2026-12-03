using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

/// <summary>
/// Avaliações dos livros lidos pelo clube (vencedores de seleções finalizadas), nota geral e ranking.
/// A nota geral é a média simples das avaliações. O ranking ordena pela nota geral e, em caso de empate,
/// pelo número de avaliações; livros com nota e quantidade iguais dividem a posição. Livros lidos sem
/// avaliação aparecem no fim, sem posição.
/// </summary>
public class BookReviewService(IAppDbContext db, UserService userService, TimeProvider clock)
{
    public sealed record RatingStats(double Average, int Count);

    public async Task<IReadOnlyList<BookRankingEntryDto>> GetRankingAsync(Guid userId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);

        var readings = await LoadReadingsAsync(null, ct);
        var bookIds = readings.Select(r => r.BookId).Distinct().ToList();
        var books = await db.Books.AsNoTracking().Where(b => bookIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        var stats = await GetStatsAsync(bookIds, ct);
        var mine = await db.BookReviews.AsNoTracking()
            .Where(r => r.UserId == userId && bookIds.Contains(r.BookId))
            .ToDictionaryAsync(r => r.BookId, r => r.Rating, ct);
        var positions = ComputePositions(bookIds, stats);

        return bookIds
            .Select(id =>
            {
                var last = readings.Where(r => r.BookId == id)
                    .OrderByDescending(r => r.ReferenceYear).ThenByDescending(r => r.ReferenceMonth).First();
                var s = stats.GetValueOrDefault(id);
                return new BookRankingEntryDto(
                    positions.TryGetValue(id, out var p) ? p : null,
                    books[id].ToDto(),
                    s is null ? null : Math.Round(s.Average, 1),
                    s?.Count ?? 0,
                    mine.TryGetValue(id, out var my) ? my : null,
                    last.ReferenceMonth,
                    last.ReferenceYear);
            })
            .OrderBy(e => e.Position ?? int.MaxValue)
            .ThenByDescending(e => e.LastReadYear * 12 + e.LastReadMonth)
            .ThenBy(e => e.Book.Title)
            .ToList();
    }

    public async Task<BookReviewsDto> GetReviewsAsync(Guid userId, Guid bookId, CancellationToken ct)
    {
        var viewer = await userService.GetActiveUserAsync(userId, ct);
        var book = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookId, ct)
                   ?? throw new NotFoundException("Livro não encontrado.");

        var allReadings = await LoadReadingsAsync(null, ct);
        var readings = allReadings.Where(r => r.BookId == bookId)
            .OrderBy(r => r.ReferenceYear).ThenBy(r => r.ReferenceMonth)
            .Select(r => new BookReadingDto(r.SelectionId, r.SelectionTitle, r.ReferenceMonth, r.ReferenceYear))
            .ToList();

        var reviews = await db.BookReviews.AsNoTracking()
            .Where(r => r.BookId == bookId)
            .Include(r => r.User)
            .OrderByDescending(r => r.UpdatedAt)
            .ToListAsync(ct);

        var distribution = Enumerable.Range(BookReview.MinRating, BookReview.MaxRating)
            .Select(star => reviews.Count(r => r.Rating == star))
            .ToList();
        var summary = new RatingSummaryDto(
            reviews.Count == 0 ? null : Math.Round(reviews.Average(r => r.Rating), 1), reviews.Count, distribution);

        // Posição deste livro no ranking de todos os livros lidos.
        var readBookIds = allReadings.Select(r => r.BookId).Distinct().ToList();
        var positions = ComputePositions(readBookIds, await GetStatsAsync(readBookIds, ct));

        var dtos = reviews.Select(r => ToDto(r, viewer)).ToList();
        return new BookReviewsDto(
            book.ToDto(),
            readings,
            summary,
            positions.TryGetValue(bookId, out var position) ? position : null,
            positions.Count,
            readings.Count > 0,
            dtos.FirstOrDefault(r => r.User.Id == userId),
            dtos);
    }

    public async Task<BookReviewDto> UpsertMineAsync(Guid userId, Guid bookId, SubmitReviewRequest request,
        CancellationToken ct)
    {
        var user = await userService.GetActiveUserAsync(userId, ct);
        if (!await db.Books.AnyAsync(b => b.Id == bookId, ct))
            throw new NotFoundException("Livro não encontrado.");
        if (!await IsReadByClubAsync(bookId, ct))
            throw new DomainException("book_not_read",
                "Só é possível avaliar livros que o clube já leu (vencedores de seleções finalizadas).");

        var now = clock.GetUtcNow().UtcDateTime;
        var review = await db.BookReviews.FirstOrDefaultAsync(r => r.BookId == bookId && r.UserId == userId, ct);
        if (review is null)
        {
            review = BookReview.Create(bookId, userId, request.Rating, request.Comment, now);
            db.BookReviews.Add(review);
        }
        else
        {
            review.Update(request.Rating, request.Comment, now);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Duas requisições simultâneas do mesmo membro: o índice único impede a duplicata.
            throw new ConflictException("Sua avaliação foi registrada ao mesmo tempo por outra requisição. Tente novamente.");
        }

        review.User = user;
        return ToDto(review, user);
    }

    public async Task DeleteMineAsync(Guid userId, Guid bookId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);
        var review = await db.BookReviews.FirstOrDefaultAsync(r => r.BookId == bookId && r.UserId == userId, ct)
                     ?? throw new NotFoundException("Você ainda não avaliou este livro.");
        db.BookReviews.Remove(review);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Remove uma avaliação: o próprio autor ou um administrador (moderação de comentários).</summary>
    public async Task DeleteAsync(Guid userId, Guid bookId, Guid reviewId, CancellationToken ct)
    {
        var user = await userService.GetActiveUserAsync(userId, ct);
        var review = await db.BookReviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.BookId == bookId, ct)
                     ?? throw new NotFoundException("Avaliação não encontrada.");
        if (review.UserId != user.Id && !user.IsAdmin)
            throw new ForbiddenException("Só o autor ou um administrador pode remover esta avaliação.");
        db.BookReviews.Remove(review);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Média (sem arredondamento) e quantidade de avaliações por livro.</summary>
    public async Task<Dictionary<Guid, RatingStats>> GetStatsAsync(IReadOnlyCollection<Guid> bookIds, CancellationToken ct)
    {
        var rows = await db.BookReviews.AsNoTracking()
            .Where(r => bookIds.Contains(r.BookId))
            .GroupBy(r => r.BookId)
            .Select(g => new { BookId = g.Key, Count = g.Count(), Sum = g.Sum(r => r.Rating) })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.BookId, r => new RatingStats(r.Sum / (double)r.Count, r.Count));
    }

    /// <summary>Posições no ranking (1 = melhor nota geral), com empates dividindo a posição ("1, 2, 2, 4").</summary>
    public static Dictionary<Guid, int> ComputePositions(IEnumerable<Guid> bookIds,
        IReadOnlyDictionary<Guid, RatingStats> stats)
    {
        var rated = bookIds.Distinct()
            .Where(stats.ContainsKey)
            .Select(id => (Id: id, Stats: stats[id]))
            .OrderByDescending(x => x.Stats.Average).ThenByDescending(x => x.Stats.Count)
            .ToList();

        var positions = new Dictionary<Guid, int>();
        for (var i = 0; i < rated.Count; i++)
        {
            var tied = i > 0 && rated[i].Stats.Count == rated[i - 1].Stats.Count &&
                       Math.Abs(rated[i].Stats.Average - rated[i - 1].Stats.Average) < 1e-9;
            positions[rated[i].Id] = tied ? positions[rated[i - 1].Id] : i + 1;
        }
        return positions;
    }

    private Task<bool> IsReadByClubAsync(Guid bookId, CancellationToken ct) =>
        db.BookSelections.AnyAsync(s => s.Status == SelectionStatus.Finished && s.WinnerBookId == bookId, ct);

    private sealed record Reading(Guid BookId, Guid SelectionId, string SelectionTitle, int ReferenceMonth, int ReferenceYear);

    private async Task<List<Reading>> LoadReadingsAsync(Guid? bookId, CancellationToken ct)
    {
        var query = db.BookSelections.AsNoTracking()
            .Where(s => s.Status == SelectionStatus.Finished && s.WinnerBookId != null);
        if (bookId is not null) query = query.Where(s => s.WinnerBookId == bookId);
        var rows = await query
            .Select(s => new { BookId = s.WinnerBookId!.Value, s.Id, s.Title, s.ReferenceMonth, s.ReferenceYear })
            .ToListAsync(ct);
        return rows.Select(r => new Reading(r.BookId, r.Id, r.Title, r.ReferenceMonth, r.ReferenceYear)).ToList();
    }

    private static BookReviewDto ToDto(BookReview r, User viewer) =>
        new(r.Id, r.User.ToSummary(), r.Rating, r.Comment, r.CreatedAt, r.UpdatedAt,
            r.UserId == viewer.Id || viewer.IsAdmin);
}
