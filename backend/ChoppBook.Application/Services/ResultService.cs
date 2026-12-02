using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

public class ResultService(IAppDbContext db, UserService userService)
{
    /// <summary>Resultados só existem após a revelação. Nenhum resultado parcial é exposto.</summary>
    public async Task<SelectionResultsDto> GetAsync(Guid selectionId, Guid userId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);
        var selection = await db.BookSelections.AsNoTracking().WithAggregate()
                            .FirstOrDefaultAsync(s => s.Id == selectionId, ct)
                        ?? throw new NotFoundException("Seleção não encontrada.");

        if (selection.Status != SelectionStatus.Finished)
            throw new ForbiddenException("O resultado desta seleção ainda não foi revelado.");

        return Build(selection);
    }

    public SelectionResultsDto Build(BookSelection selection)
    {
        var users = selection.Participants.ToDictionary(p => p.UserId, p => p.User);
        var nominatorsByBook = selection.Nominations
            .GroupBy(n => n.BookId)
            .ToDictionary(g => g.Key, g => g.Select(n => n.UserId).Distinct()
                .Where(users.ContainsKey).Select(id => users[id].ToSummary()).ToList());
        var booksById = selection.Nominations.Select(n => n.Book).DistinctBy(b => b.Id).ToDictionary(b => b.Id);

        var totalPoints = selection.Results.Sum(r => r.TotalPoints);

        var ranking = selection.Results
            .OrderBy(r => r.FinalPosition)
            .Select(r => new RankingEntryDto(
                r.FinalPosition,
                (r.Book ?? booksById[r.BookId]).ToDto(),
                r.FirstPlaceVotes,
                r.SecondPlaceVotes,
                r.ThirdPlaceVotes,
                r.TotalPoints,
                totalPoints == 0 ? 0 : Math.Round(r.TotalPoints * 100.0 / totalPoints, 1),
                r.IsWinner,
                r.DecidedByDraw,
                nominatorsByBook.GetValueOrDefault(r.BookId) ?? []))
            .ToList();

        var winner = ranking.First(r => r.IsWinner);

        return new SelectionResultsDto(
            selection.Id,
            selection.Title,
            selection.ReferenceMonth,
            selection.ReferenceYear,
            selection.FinishedAt ?? DateTime.UtcNow,
            selection.Participants.Count(p => p.HasVoted),
            totalPoints,
            winner.DecidedByDraw,
            winner,
            ranking);
    }
}
