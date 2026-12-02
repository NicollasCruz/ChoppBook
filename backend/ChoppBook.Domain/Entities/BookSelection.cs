using ChoppBook.Domain.Common;
using ChoppBook.Domain.Enums;
using ChoppBook.Domain.Services;

namespace ChoppBook.Domain.Entities;

public sealed record NominationInput(Book Book, string? Justification);

public sealed record VotingOption(Book Book, IReadOnlyList<Guid> NominatorIds, IReadOnlyList<string> Justifications);

/// <summary>
/// Agregado principal: uma seleção de livro do mês. Concentra a máquina de estados e as regras de
/// indicação e votação. Toda alteração de estado renova o <see cref="ConcurrencyStamp"/>, o que
/// serializa escritas concorrentes (concorrência otimista).
/// </summary>
public class BookSelection
{
    public const int NominationsPerParticipant = 3;
    public const int MinParticipants = 2;

    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int ReferenceMonth { get; set; }
    public int ReferenceYear { get; set; }
    public SelectionStatus Status { get; set; }
    public int MinPages { get; set; }
    public int MaxPages { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public User CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime? NominationDeadline { get; set; }
    public DateTime? VotingDeadline { get; set; }
    public DateTime? VotingStartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? WinnerBookId { get; set; }
    public Book? WinnerBook { get; set; }
    public Guid ConcurrencyStamp { get; set; }

    public List<SelectionParticipant> Participants { get; set; } = [];
    public List<BookNomination> Nominations { get; set; } = [];
    public List<Vote> Votes { get; set; } = [];
    public List<SelectionResult> Results { get; set; } = [];

    public static BookSelection Create(
        string title, int referenceMonth, int referenceYear, int minPages, int maxPages,
        IReadOnlyCollection<Guid> participantIds, Guid createdByUserId,
        DateTime? nominationDeadline, DateTime? votingDeadline, string? notes, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("invalid_title", "Informe o nome da seleção.");
        if (title.Trim().Length > 120)
            throw new DomainException("invalid_title", "O nome da seleção deve ter no máximo 120 caracteres.");
        if (referenceMonth is < 1 or > 12)
            throw new DomainException("invalid_month", "Mês de referência inválido.");
        if (referenceYear is < 2000 or > 2100)
            throw new DomainException("invalid_year", "Ano de referência inválido.");
        if (minPages < 1 || maxPages < minPages || maxPages > 10_000)
            throw new DomainException("invalid_page_range",
                "O limite de páginas é inválido: o mínimo deve ser positivo e menor ou igual ao máximo.");

        var distinctParticipants = participantIds.Distinct().ToList();
        if (distinctParticipants.Count < MinParticipants)
            throw new DomainException("invalid_participants",
                $"A seleção precisa de pelo menos {MinParticipants} participantes.");

        if (nominationDeadline is not null && nominationDeadline <= now)
            throw new DomainException("invalid_deadline", "O prazo para indicações deve estar no futuro.");
        if (votingDeadline is not null && votingDeadline <= now)
            throw new DomainException("invalid_deadline", "O prazo para votação deve estar no futuro.");
        if (nominationDeadline is not null && votingDeadline is not null && votingDeadline <= nominationDeadline)
            throw new DomainException("invalid_deadline", "O prazo para votação deve ser posterior ao prazo de indicações.");

        var selection = new BookSelection
        {
            Id = Guid.NewGuid(),
            Title = title.Trim(),
            ReferenceMonth = referenceMonth,
            ReferenceYear = referenceYear,
            MinPages = minPages,
            MaxPages = maxPages,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedByUserId = createdByUserId,
            CreatedAt = now,
            NominationDeadline = nominationDeadline,
            VotingDeadline = votingDeadline,
            Status = SelectionStatus.AwaitingNominations,
            ConcurrencyStamp = Guid.NewGuid()
        };

        selection.Participants = distinctParticipants
            .Select(userId => new SelectionParticipant { Id = Guid.NewGuid(), SelectionId = selection.Id, UserId = userId })
            .ToList();

        return selection;
    }

    public bool IsParticipant(Guid userId) => Participants.Any(p => p.UserId == userId);

    public SelectionParticipant GetParticipant(Guid userId) =>
        Participants.FirstOrDefault(p => p.UserId == userId)
        ?? throw new DomainException("not_participant", "Você não é participante desta seleção.");

    public bool AllNominated => Participants.Count > 0 && Participants.All(p => p.HasNominated);
    public bool AllVoted => Participants.Count > 0 && Participants.All(p => p.HasVoted);

    public bool IsNominationDeadlinePassed(DateTime now) => NominationDeadline is not null && now > NominationDeadline;
    public bool IsVotingDeadlinePassed(DateTime now) => VotingDeadline is not null && now > VotingDeadline;

    // ---------------------------------------------------------------- Indicações

    public void ReplaceNominations(Guid userId, IReadOnlyList<NominationInput> items, DateTime now)
    {
        if (!Status.AcceptsNominations())
            throw new DomainException("nominations_closed", "A fase de indicações não está aberta.");
        if (IsNominationDeadlinePassed(now))
            throw new DomainException("nomination_deadline_passed", "O prazo para indicações já foi encerrado.");

        var participant = GetParticipant(userId);

        if (items.Count != NominationsPerParticipant)
            throw new DomainException("invalid_nomination_count",
                $"Você deve indicar exatamente {NominationsPerParticipant} livros.");
        if (items.Select(i => i.Book.Id).Distinct().Count() != items.Count)
            throw new DomainException("duplicate_nomination", "Os três livros indicados devem ser diferentes.");

        foreach (var item in items)
        {
            if (item.Book.PageCount < MinPages || item.Book.PageCount > MaxPages)
                throw new DomainException("page_limit",
                    $"\"{item.Book.Title}\" possui {item.Book.PageCount} páginas; o limite desta seleção é de {MinPages} a {MaxPages} páginas.");
        }

        Nominations.RemoveAll(n => n.UserId == userId);
        foreach (var item in items)
        {
            Nominations.Add(new BookNomination
            {
                Id = Guid.NewGuid(),
                SelectionId = Id,
                BookId = item.Book.Id,
                Book = item.Book,
                UserId = userId,
                Justification = string.IsNullOrWhiteSpace(item.Justification) ? null : item.Justification.Trim(),
                CreatedAt = now
            });
        }

        participant.NominationSubmittedAt = now;

        if (Status == SelectionStatus.AwaitingNominations && AllNominated)
            Status = SelectionStatus.NominationsCompleted;

        Touch();
    }

    /// <summary>Indicações consolidadas: um livro indicado por várias pessoas vira uma única opção.</summary>
    public IReadOnlyList<VotingOption> GetVotingOptions() =>
        Nominations
            .GroupBy(n => n.BookId)
            .Select(g => new VotingOption(
                g.First().Book,
                g.Select(n => n.UserId).Distinct().ToList(),
                g.Where(n => n.Justification != null).Select(n => n.Justification!).ToList()))
            .ToList();

    public int EligibleOptionsCount(Guid userId) =>
        GetVotingOptions().Count(o => !o.NominatorIds.Contains(userId));

    public IReadOnlyList<Guid> ParticipantsWithoutEnoughOptions() =>
        Participants
            .Where(p => EligibleOptionsCount(p.UserId) < Vote.BallotSize)
            .Select(p => p.UserId)
            .ToList();

    public void ReopenNominations(DateTime? newNominationDeadline, DateTime now)
    {
        if (!Status.AcceptsNominations())
            throw new DomainException("invalid_transition", "Só é possível reabrir as indicações antes do início da votação.");
        if (newNominationDeadline is not null && newNominationDeadline <= now)
            throw new DomainException("invalid_deadline", "O novo prazo para indicações deve estar no futuro.");

        if (newNominationDeadline is not null)
        {
            NominationDeadline = newNominationDeadline;
            if (VotingDeadline is not null && VotingDeadline <= newNominationDeadline)
                VotingDeadline = null;
        }

        if (Status == SelectionStatus.NominationsCompleted)
        {
            // Quem tem indicações repetidas com outros participantes precisa revisá-las.
            var sharedBookIds = Nominations
                .GroupBy(n => n.BookId)
                .Where(g => g.Select(n => n.UserId).Distinct().Count() > 1)
                .Select(g => g.Key)
                .ToHashSet();

            var toReview = Participants
                .Where(p => Nominations.Any(n => n.UserId == p.UserId && sharedBookIds.Contains(n.BookId)))
                .ToList();
            if (toReview.Count == 0) toReview = Participants;

            foreach (var p in toReview) p.NominationSubmittedAt = null;
            Status = SelectionStatus.AwaitingNominations;
        }

        Touch();
    }

    // ---------------------------------------------------------------- Votação

    public void StartVoting(DateTime now)
    {
        if (Status != SelectionStatus.NominationsCompleted || !AllNominated)
            throw new DomainException("invalid_transition",
                "A votação só pode ser iniciada quando todos os participantes concluírem suas indicações.");
        if (ParticipantsWithoutEnoughOptions().Count > 0)
            throw new DomainException("insufficient_options",
                "Há participantes sem pelo menos três livros elegíveis para votar. Reabra as indicações para correção.");

        Status = SelectionStatus.VotingOpen;
        VotingStartedAt = now;
        Touch();
    }

    public void SubmitBallot(Guid userId, IReadOnlyList<BallotEntry> ballot, DateTime now)
    {
        if (Status != SelectionStatus.VotingOpen)
            throw new DomainException("voting_closed", "A votação não está aberta.");
        if (IsVotingDeadlinePassed(now))
            throw new DomainException("voting_deadline_passed", "O prazo para votação já foi encerrado.");

        var participant = GetParticipant(userId);

        if (ballot.Count != Vote.BallotSize)
            throw new DomainException("invalid_ballot", "Selecione exatamente três livros.");

        var positions = ballot.Select(b => b.Position).OrderBy(p => p).ToList();
        if (!positions.SequenceEqual([1, 2, 3]))
            throw new DomainException("invalid_positions", "As posições devem ser 1º, 2º e 3º lugar, sem repetição.");

        if (ballot.Select(b => b.BookId).Distinct().Count() != Vote.BallotSize)
            throw new DomainException("duplicate_vote", "Não é permitido votar mais de uma vez no mesmo livro.");

        var options = GetVotingOptions().ToDictionary(o => o.Book.Id);
        foreach (var entry in ballot)
        {
            if (!options.TryGetValue(entry.BookId, out var option))
                throw new DomainException("invalid_option", "Um dos livros escolhidos não é uma opção desta votação.");
            if (option.NominatorIds.Contains(userId))
                throw new DomainException("own_nomination", "Não é permitido votar em um livro que você indicou.");
        }

        Votes.RemoveAll(v => v.UserId == userId);
        foreach (var entry in ballot)
        {
            Votes.Add(new Vote
            {
                Id = Guid.NewGuid(),
                SelectionId = Id,
                UserId = userId,
                BookId = entry.BookId,
                Position = entry.Position,
                CreatedAt = now
            });
        }

        participant.VoteSubmittedAt = now;

        if (AllVoted) Status = SelectionStatus.VotingCompleted;

        Touch();
    }

    /// <summary>
    /// O resultado pode ser revelado quando todos votaram ou, se o prazo de votação expirou,
    /// com os votos registrados até então (desde que exista ao menos um).
    /// </summary>
    public bool CanBeFinished(DateTime now) =>
        Status == SelectionStatus.VotingCompleted ||
        (Status == SelectionStatus.VotingOpen && IsVotingDeadlinePassed(now) && Participants.Any(p => p.HasVoted));

    public void Finish(IRandomSource random, DateTime now)
    {
        if (!CanBeFinished(now))
            throw new DomainException("invalid_transition",
                "O resultado só pode ser revelado após a conclusão da votação.");

        var tally = VoteTallyCalculator.Calculate(
            GetVotingOptions().Select(o => o.Book.Id),
            Votes.Select(v => new BallotEntry(v.BookId, v.Position)),
            random);

        Results = tally.Select(t => new SelectionResult
        {
            Id = Guid.NewGuid(),
            SelectionId = Id,
            BookId = t.BookId,
            FirstPlaceVotes = t.FirstPlaceVotes,
            SecondPlaceVotes = t.SecondPlaceVotes,
            ThirdPlaceVotes = t.ThirdPlaceVotes,
            TotalPoints = t.TotalPoints,
            FinalPosition = t.FinalPosition,
            IsWinner = t.IsWinner,
            DecidedByDraw = t.DecidedByDraw
        }).ToList();

        WinnerBookId = tally.First(t => t.IsWinner).BookId;
        Status = SelectionStatus.Finished;
        FinishedAt = now;
        Touch();
    }

    public void Cancel(DateTime now)
    {
        if (!Status.IsActive())
            throw new DomainException("invalid_transition", "Esta seleção já foi encerrada e não pode ser cancelada.");

        Status = SelectionStatus.Cancelled;
        CancelledAt = now;
        Touch();
    }

    private void Touch() => ConcurrencyStamp = Guid.NewGuid();
}
