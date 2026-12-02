using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

public static class SelectionActions
{
    public const string Nominate = "nominate";
    public const string Vote = "vote";
    public const string StartVoting = "startVoting";
    public const string ReopenNominations = "reopenNominations";
    public const string Finish = "finish";
    public const string Cancel = "cancel";
    public const string ViewOptions = "viewOptions";
    public const string ViewResults = "viewResults";
}

public class SelectionService(
    IAppDbContext db,
    UserService userService,
    ClubSettingsService settingsService,
    ResultService resultService,
    ISelectionNotifier notifier,
    IRandomSource random,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<SelectionSummaryDto>> ListAsync(SelectionStatus? status, CancellationToken ct)
    {
        var query = db.BookSelections.AsNoTracking().WithSummary();
        if (status is not null) query = query.Where(s => s.Status == status);

        var selections = await query
            .OrderByDescending(s => s.ReferenceYear).ThenByDescending(s => s.ReferenceMonth)
            .ThenByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        return selections.Select(s => s.ToSummary()).ToList();
    }

    public async Task<SelectionDetailDto?> GetActiveAsync(Guid userId, CancellationToken ct)
    {
        var id = await db.BookSelections.Active().Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
        return id is null ? null : await GetAsync(id.Value, userId, ct);
    }

    public async Task<SelectionDetailDto> GetAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var user = await userService.GetActiveUserAsync(userId, ct);
        var selection = await db.BookSelections.AsNoTracking().WithAggregate().FirstOrDefaultAsync(s => s.Id == id, ct)
                        ?? throw new NotFoundException("Seleção não encontrada.");
        return BuildDetail(selection, user);
    }

    public async Task<SelectionDetailDto> CreateAsync(Guid userId, CreateSelectionRequest request, CancellationToken ct)
    {
        var id = await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var user = await userService.GetActiveUserAsync(userId, ct);
            var settings = await settingsService.GetEntityAsync(ct);
            if (!Permissions.MayCreateSelections(user, settings))
                throw new ForbiddenException("Você não tem permissão para criar seleções.");

            if (await db.BookSelections.Active().AnyAsync(ct))
                throw new DomainException("active_selection_exists",
                    "Já existe uma seleção em andamento. Finalize ou cancele a seleção atual antes de criar outra.");

            var participantIds = request.ParticipantIds.Distinct().ToList();
            var activeParticipants = await db.Users.CountAsync(u => participantIds.Contains(u.Id) && u.IsActive, ct);
            if (activeParticipants != participantIds.Count)
                throw new ValidationException("Todos os participantes devem ser membros ativos do clube.");

            var selection = BookSelection.Create(
                request.Title, request.ReferenceMonth, request.ReferenceYear,
                request.MinPages ?? settings.DefaultMinPages, request.MaxPages ?? settings.DefaultMaxPages,
                participantIds, user.Id, ToUtc(request.NominationDeadline), ToUtc(request.VotingDeadline),
                request.Notes, Now);

            // Renova o token do clube: duas criações simultâneas não podem ambas ter sucesso.
            settings.SelectionLock = Guid.NewGuid();
            db.BookSelections.Add(selection);
            await db.SaveChangesAsync(ct);
            return selection.Id;
        });

        await notifier.SelectionChangedAsync(id, ct);
        return await GetAsync(id, userId, ct);
    }

    public Task<SelectionDetailDto> StartVotingAsync(Guid id, Guid userId, CancellationToken ct) =>
        ManageAsync(id, userId, ct, (selection, _) =>
        {
            if (selection.Status == SelectionStatus.NominationsCompleted)
            {
                var missing = selection.ParticipantsWithoutEnoughOptions();
                if (missing.Count > 0)
                {
                    var names = selection.Participants.Where(p => missing.Contains(p.UserId)).Select(p => p.User.Name);
                    throw new DomainException("insufficient_options",
                        $"Não há opções suficientes para: {string.Join(", ", names)}. " +
                        "Cada participante precisa de pelo menos três livros elegíveis (que não tenha indicado). " +
                        "Reabra as indicações para correção.");
                }
            }
            selection.StartVoting(Now);
        });

    public Task<SelectionDetailDto> ReopenNominationsAsync(Guid id, Guid userId, ReopenNominationsRequest request,
        CancellationToken ct) =>
        ManageAsync(id, userId, ct, (selection, _) => selection.ReopenNominations(ToUtc(request.NominationDeadline), Now));

    public Task<SelectionDetailDto> CancelAsync(Guid id, Guid userId, CancellationToken ct) =>
        ManageAsync(id, userId, ct, (selection, _) => selection.Cancel(Now));

    /// <summary>
    /// Revela o resultado. Executa a apuração em transação e é idempotente: chamadas repetidas
    /// (ou simultâneas) retornam o mesmo resultado persistido, sem novo sorteio.
    /// </summary>
    public async Task<SelectionResultsDto> FinishAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var changed = false;
        var results = await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var user = await userService.GetActiveUserAsync(userId, ct);
            var selection = await db.LoadAggregateAsync(id, ct);

            if (!Permissions.CanManageSelection(user, selection))
                throw new ForbiddenException("Apenas quem criou a seleção (ou um administrador) pode revelar o resultado.");

            if (selection.Status != SelectionStatus.Finished)
            {
                selection.Finish(random, Now);
                await db.SaveChangesAsync(ct);
                changed = true;
            }

            await transaction.CommitAsync(ct);
            return resultService.Build(selection);
        });

        if (changed) await notifier.SelectionChangedAsync(id, ct);
        return results;
    }

    private async Task<SelectionDetailDto> ManageAsync(Guid id, Guid userId, CancellationToken ct,
        Action<BookSelection, User> action)
    {
        await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var user = await userService.GetActiveUserAsync(userId, ct);
            var selection = await db.LoadAggregateAsync(id, ct);
            if (!Permissions.CanManageSelection(user, selection))
                throw new ForbiddenException("Apenas quem criou a seleção (ou um administrador) pode conduzir suas etapas.");

            action(selection, user);
            await db.SaveChangesAsync(ct);
        });

        await notifier.SelectionChangedAsync(id, ct);
        return await GetAsync(id, userId, ct);
    }

    internal SelectionDetailDto BuildDetail(BookSelection s, User viewer)
    {
        var now = Now;
        var participant = s.Participants.FirstOrDefault(p => p.UserId == viewer.Id);
        var canManage = Permissions.CanManageSelection(viewer, s);

        var actions = new List<string>();
        if (participant is not null && s.Status.AcceptsNominations() && !s.IsNominationDeadlinePassed(now))
            actions.Add(SelectionActions.Nominate);
        if (participant is not null && s.Status == SelectionStatus.VotingOpen && !s.IsVotingDeadlinePassed(now))
            actions.Add(SelectionActions.Vote);
        if (canManage && s.Status == SelectionStatus.NominationsCompleted)
            actions.Add(SelectionActions.StartVoting);
        if (canManage && s.Status.AcceptsNominations())
            actions.Add(SelectionActions.ReopenNominations);
        if (canManage && s.CanBeFinished(now))
            actions.Add(SelectionActions.Finish);
        if (canManage && s.Status.IsActive())
            actions.Add(SelectionActions.Cancel);
        if (s.Status.NominationsRevealed())
            actions.Add(SelectionActions.ViewOptions);
        if (s.Status == SelectionStatus.Finished)
            actions.Add(SelectionActions.ViewResults);

        var withoutOptions = canManage && s.Status == SelectionStatus.NominationsCompleted
            ? s.Participants.Where(p => s.ParticipantsWithoutEnoughOptions().Contains(p.UserId)).Select(p => p.User.Name).ToList()
            : [];

        var viewerDto = new SelectionViewerDto(
            participant is not null,
            participant?.HasNominated ?? false,
            participant?.HasVoted ?? false,
            canManage,
            actions,
            withoutOptions);

        var participants = s.Participants
            .OrderBy(p => p.User.Name)
            .Select(p => new ParticipantStatusDto(p.UserId, p.User.Name, p.User.ProfileImageUrl, p.HasNominated, p.HasVoted))
            .ToList();

        return new SelectionDetailDto(
            s.Id, s.Title, s.ReferenceMonth, s.ReferenceYear, s.Status, s.MinPages, s.MaxPages, s.Notes,
            s.CreatedBy.ToSummary(), s.CreatedAt, s.NominationDeadline, s.VotingDeadline, s.VotingStartedAt,
            s.FinishedAt, s.CancelledAt, s.WinnerBook?.ToDto(), s.ToProgress(), participants, viewerDto);
    }

    private static DateTime? ToUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Utc } v => v,
        { Kind: DateTimeKind.Local } v => v.ToUniversalTime(),
        var v => DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)
    };
}
