using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using ChoppBook.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

/// <summary>Consultas de leitura: dashboard, "Nossa estante" e estatísticas do clube.</summary>
public class ClubOverviewService(
    IAppDbContext db,
    UserService userService,
    ClubSettingsService settingsService,
    SelectionService selectionService,
    BookReviewService reviewService,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<BookshelfEntryDto>> GetBookshelfAsync(int? year, string? author, string? title,
        CancellationToken ct)
    {
        var query = db.BookSelections.AsNoTracking()
            .Where(s => s.Status == SelectionStatus.Finished && s.WinnerBookId != null);

        if (year is not null) query = query.Where(s => s.ReferenceYear == year);

        var normalizedAuthor = BookNormalizer.NormalizeText(author);
        if (normalizedAuthor.Length > 0)
            query = query.Where(s => s.WinnerBook!.NormalizedAuthor.Contains(normalizedAuthor));

        var normalizedTitle = BookNormalizer.NormalizeText(title);
        if (normalizedTitle.Length > 0)
            query = query.Where(s => s.WinnerBook!.NormalizedTitle.Contains(normalizedTitle));

        var selections = await query
            .Include(s => s.WinnerBook)
            .Include(s => s.Results)
            .Include(s => s.Nominations).ThenInclude(n => n.User)
            .AsSplitQuery()
            .OrderByDescending(s => s.ReferenceYear).ThenByDescending(s => s.ReferenceMonth)
            .ThenByDescending(s => s.FinishedAt)
            .ToListAsync(ct);

        var ratings = await reviewService.GetStatsAsync(selections.Select(s => s.WinnerBookId!.Value).Distinct().ToList(), ct);
        return selections.Select(s => ToShelfEntry(s, ratings)).ToList();
    }

    public async Task<DashboardDto> GetDashboardAsync(Guid userId, CancellationToken ct)
    {
        var user = await userService.GetActiveUserAsync(userId, ct);
        var settings = await settingsService.GetEntityAsync(ct);
        var shelf = await GetBookshelfAsync(null, null, null, ct);
        var now = clock.GetUtcNow().UtcDateTime;

        // Livro do mês: a leitura vencedora do mês atual ou, se ainda não houver, a mais recente.
        var current = shelf.FirstOrDefault(e => e.ReferenceYear == now.Year && e.ReferenceMonth == now.Month)
                      ?? shelf.FirstOrDefault();

        var active = await selectionService.GetActiveAsync(userId, ct);
        var pending = new List<PendingActionDto>();
        if (active is not null)
        {
            var route = $"/selections/{active.Id}";
            var actions = active.Viewer.AvailableActions;
            if (actions.Contains(SelectionActions.Nominate) && !active.Viewer.HasNominated)
                pending.Add(new("nominate", "Indique seus três livros para esta seleção.", active.Id, route + "/nominate"));
            if (actions.Contains(SelectionActions.Vote) && !active.Viewer.HasVoted)
                pending.Add(new("vote", "A votação está aberta: escolha o seu Top 3.", active.Id, route + "/vote"));
            if (actions.Contains(SelectionActions.StartVoting))
                pending.Add(new("startVoting", "Todos indicaram! Inicie a votação quando quiser.", active.Id, route));
            if (actions.Contains(SelectionActions.Finish))
                pending.Add(new("finish", "A votação foi concluída. Revele o resultado!", active.Id, route));
        }

        return new DashboardDto(
            user.Name,
            current,
            active,
            pending,
            shelf.Take(6).ToList(),
            Permissions.MayCreateSelections(user, settings) && active is null);
    }

    public async Task<StatisticsDto> GetStatisticsAsync(CancellationToken ct)
    {
        var finished = await db.BookSelections.AsNoTracking()
            .Where(s => s.Status == SelectionStatus.Finished && s.WinnerBookId != null)
            .Include(s => s.WinnerBook)
            .Include(s => s.Results)
            .Include(s => s.Nominations).ThenInclude(n => n.User)
            .AsSplitQuery()
            .OrderBy(s => s.ReferenceYear).ThenBy(s => s.ReferenceMonth)
            .ToListAsync(ct);

        var winners = finished.Select(s => s.WinnerBook!).ToList();
        var ratings = await reviewService.GetStatsAsync(winners.Select(b => b.Id).Distinct().ToList(), ct);
        var totalPages = winners.Sum(b => b.PageCount);

        var totalNominations = await db.BookNominations.AsNoTracking()
            .CountAsync(n => n.Selection.Status != SelectionStatus.Cancelled, ct);
        var totalBallots = await db.SelectionParticipants.AsNoTracking()
            .CountAsync(p => p.VoteSubmittedAt != null && p.Selection.Status != SelectionStatus.Cancelled, ct);

        var topNominators = finished
            .SelectMany(s => s.Nominations.Where(n => n.BookId == s.WinnerBookId).Select(n => n.User).DistinctBy(u => u.Id))
            .GroupBy(u => u.Id)
            .Select(g => new NamedCountDto(g.Key, g.First().Name, g.Count()))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Name)
            .Take(5)
            .ToList();

        var topAuthors = winners
            .GroupBy(b => b.NormalizedAuthor)
            .Select(g => new NamedCountDto(null, g.First().Author, g.Count()))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Name)
            .Take(5)
            .ToList();

        // Participação: em seleções concluídas, considera indicação e voto enviados.
        var participations = await db.SelectionParticipants.AsNoTracking()
            .Where(p => p.Selection.Status == SelectionStatus.Finished)
            .Select(p => new { p.UserId, p.User.Name, p.User.ProfileImageUrl, p.NominationSubmittedAt, p.VoteSubmittedAt })
            .ToListAsync(ct);

        var participation = participations
            .GroupBy(p => p.UserId)
            .Select(g =>
            {
                var selections = g.Count();
                var nominated = g.Count(p => p.NominationSubmittedAt != null);
                var voted = g.Count(p => p.VoteSubmittedAt != null);
                var rate = selections == 0 ? 0 : Math.Round((nominated + voted) * 100.0 / (selections * 2), 1);
                return new MemberParticipationDto(g.Key, g.First().Name, g.First().ProfileImageUrl, selections,
                    nominated, voted, rate);
            })
            .OrderByDescending(m => m.ParticipationRate).ThenBy(m => m.Name)
            .ToList();

        return new StatisticsDto(
            winners.Count,
            totalPages,
            winners.Count == 0 ? 0 : Math.Round(totalPages / (double)winners.Count, 1),
            totalNominations,
            totalBallots,
            finished.Count,
            topNominators,
            topAuthors,
            participation,
            finished.Select(s => ToShelfEntry(s, ratings)).ToList());
    }

    private static BookshelfEntryDto ToShelfEntry(BookSelection s,
        IReadOnlyDictionary<Guid, BookReviewService.RatingStats> ratings)
    {
        var winner = s.WinnerBook!;
        var result = s.Results.FirstOrDefault(r => r.BookId == winner.Id);
        var nominators = s.Nominations
            .Where(n => n.BookId == winner.Id)
            .Select(n => n.User)
            .DistinctBy(u => u.Id)
            .Select(u => u.ToSummary())
            .ToList();

        return new BookshelfEntryDto(s.Id, s.Title, s.ReferenceMonth, s.ReferenceYear, winner.ToDto(),
            result?.TotalPoints ?? 0, nominators, s.FinishedAt ?? s.CreatedAt,
            ratings.TryGetValue(winner.Id, out var r) ? Math.Round(r.Average, 1) : null, r?.Count ?? 0);
    }
}
