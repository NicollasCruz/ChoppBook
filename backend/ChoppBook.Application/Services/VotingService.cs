using System.Security.Cryptography;
using System.Text;
using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Enums;
using ChoppBook.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

public class VotingService(
    IAppDbContext db,
    UserService userService,
    ISelectionNotifier notifier,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Opções de voto em ordem aleatória (estável por usuário e seleção). Livros indicados pelo
    /// próprio usuário aparecem como inelegíveis. Nenhuma pontuação é exposta.
    /// </summary>
    public async Task<IReadOnlyList<VotingOptionDto>> GetOptionsAsync(Guid selectionId, Guid userId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);
        var selection = await db.BookSelections.AsNoTracking().WithAggregate()
                            .FirstOrDefaultAsync(s => s.Id == selectionId, ct)
                        ?? throw new NotFoundException("Seleção não encontrada.");

        if (!selection.Status.NominationsRevealed())
            throw new ForbiddenException("As opções de voto ficam disponíveis apenas após a abertura da votação.");

        var seed = BitConverter.ToInt32(SHA256.HashData(Encoding.UTF8.GetBytes($"{selectionId}:{userId}")));
        var rng = new Random(seed);

        return selection.GetVotingOptions()
            .OrderBy(o => o.Book.Id)
            .Select(o => new { Option = o, Key = rng.Next() })
            .OrderBy(x => x.Key)
            .Select(x => new VotingOptionDto(x.Option.Book.ToDto(), x.Option.Justifications,
                IsEligible: !x.Option.NominatorIds.Contains(userId)))
            .ToList();
    }

    /// <summary>A própria cédula do usuário. Votos de outros participantes nunca são expostos.</summary>
    public async Task<MyVoteDto> GetMineAsync(Guid selectionId, Guid userId, CancellationToken ct)
    {
        await userService.GetActiveUserAsync(userId, ct);
        var selection = await db.BookSelections.AsNoTracking()
                            .Include(s => s.Participants)
                            .FirstOrDefaultAsync(s => s.Id == selectionId, ct)
                        ?? throw new NotFoundException("Seleção não encontrada.");
        var participant = selection.GetParticipant(userId);

        var votes = await db.Votes.AsNoTracking()
            .Where(v => v.SelectionId == selectionId && v.UserId == userId)
            .OrderBy(v => v.Position)
            .Select(v => new VoteEntryDto(v.BookId, v.Position))
            .ToListAsync(ct);

        var canEdit = selection.Status == SelectionStatus.VotingOpen && !selection.IsVotingDeadlinePassed(Now);
        return new MyVoteDto(votes, participant.VoteSubmittedAt, canEdit);
    }

    public async Task<MyVoteDto> SubmitMineAsync(Guid selectionId, Guid userId, SubmitVoteRequest request,
        CancellationToken ct)
    {
        if (request.Votes is null)
            throw new ValidationException("Selecione exatamente três livros.");

        await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            await userService.GetActiveUserAsync(userId, ct);
            var selection = await db.LoadAggregateAsync(selectionId, ct);
            selection.SubmitBallot(userId, request.Votes.Select(v => new BallotEntry(v.BookId, v.Position)).ToList(), Now);
            await db.SaveChangesAsync(ct);
        });

        await notifier.SelectionChangedAsync(selectionId, ct);
        return await GetMineAsync(selectionId, userId, ct);
    }
}
