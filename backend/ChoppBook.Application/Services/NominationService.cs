using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

public class NominationService(
    IAppDbContext db,
    UserService userService,
    BookService bookService,
    ISelectionNotifier notifier,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<MyNominationsDto> GetMineAsync(Guid selectionId, Guid userId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);
        var selection = await db.BookSelections.AsNoTracking().WithAggregate()
                            .FirstOrDefaultAsync(s => s.Id == selectionId, ct)
                        ?? throw new NotFoundException("Seleção não encontrada.");
        var participant = selection.GetParticipant(userId);

        var items = selection.Nominations
            .Where(n => n.UserId == userId)
            .OrderBy(n => n.CreatedAt).ThenBy(n => n.Book.Title)
            .Select(n => new MyNominationDto(n.Book.ToDto(), n.Justification))
            .ToList();

        var canEdit = selection.Status.AcceptsNominations() && !selection.IsNominationDeadlinePassed(Now);
        return new MyNominationsDto(items, participant.NominationSubmittedAt, selection.MinPages, selection.MaxPages, canEdit);
    }

    /// <summary>Envia (ou substitui) as três indicações do usuário.</summary>
    public async Task<MyNominationsDto> SubmitMineAsync(Guid selectionId, Guid userId, SubmitNominationsRequest request,
        CancellationToken ct)
    {
        if (request.Items is null || request.Items.Count != BookSelection.NominationsPerParticipant)
            throw new ValidationException($"Você deve indicar exatamente {BookSelection.NominationsPerParticipant} livros.");

        await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            await userService.GetActiveUserAsync(userId, ct);
            var selection = await db.LoadAggregateAsync(selectionId, ct);
            selection.GetParticipant(userId);

            var now = Now;
            var inputs = new List<NominationInput>();
            foreach (var item in request.Items)
            {
                var book = await bookService.ResolveAsync(item, now, ct);
                inputs.Add(new NominationInput(book, item.Justification));
            }

            selection.ReplaceNominations(userId, inputs, now);
            await db.SaveChangesAsync(ct);
        });

        await notifier.SelectionChangedAsync(selectionId, ct);
        return await GetMineAsync(selectionId, userId, ct);
    }

    /// <summary>
    /// Lista consolidada de indicações. Fica oculta até a abertura da votação; os nomes de quem
    /// indicou cada livro só são revelados com o resultado final.
    /// </summary>
    public async Task<IReadOnlyList<NominationOptionDto>> GetAllAsync(Guid selectionId, Guid userId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);
        var selection = await db.BookSelections.AsNoTracking().WithAggregate()
                            .FirstOrDefaultAsync(s => s.Id == selectionId, ct)
                        ?? throw new NotFoundException("Seleção não encontrada.");

        if (!selection.Status.NominationsRevealed())
            throw new ForbiddenException("As indicações ficam ocultas até a abertura da votação.");

        var revealNominators = selection.Status == SelectionStatus.Finished;
        var users = selection.Participants.ToDictionary(p => p.UserId, p => p.User);

        return selection.GetVotingOptions()
            .OrderBy(o => o.Book.Title)
            .Select(o => new NominationOptionDto(
                o.Book.ToDto(),
                o.Justifications,
                o.NominatorIds.Count,
                o.NominatorIds.Contains(userId),
                revealNominators
                    ? o.NominatorIds.Where(users.ContainsKey).Select(id => users[id].ToSummary()).ToList()
                    : null))
            .ToList();
    }
}
