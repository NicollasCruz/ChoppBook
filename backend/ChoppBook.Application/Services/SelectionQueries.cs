using ChoppBook.Application.Common;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

internal static class SelectionQueries
{
    /// <summary>Carrega o agregado completo (participantes, indicações, votos e resultados).</summary>
    public static IQueryable<BookSelection> WithAggregate(this IQueryable<BookSelection> query) =>
        query
            .Include(s => s.CreatedBy)
            .Include(s => s.WinnerBook)
            .Include(s => s.Participants).ThenInclude(p => p.User)
            .Include(s => s.Nominations).ThenInclude(n => n.Book)
            .Include(s => s.Votes)
            .Include(s => s.Results).ThenInclude(r => r.Book)
            .AsSplitQuery();

    public static IQueryable<BookSelection> WithSummary(this IQueryable<BookSelection> query) =>
        query
            .Include(s => s.CreatedBy)
            .Include(s => s.WinnerBook)
            .Include(s => s.Participants)
            .AsSplitQuery();

    public static IQueryable<BookSelection> Active(this IQueryable<BookSelection> query) =>
        query.Where(s => s.Status != SelectionStatus.Finished && s.Status != SelectionStatus.Cancelled);

    public static async Task<BookSelection> LoadAggregateAsync(this IAppDbContext db, Guid id, CancellationToken ct) =>
        await db.BookSelections.WithAggregate().FirstOrDefaultAsync(s => s.Id == id, ct)
        ?? throw new NotFoundException("Seleção não encontrada.");
}
