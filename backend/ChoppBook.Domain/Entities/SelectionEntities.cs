namespace ChoppBook.Domain.Entities;

public class SelectionParticipant
{
    public Guid Id { get; set; }
    public Guid SelectionId { get; set; }
    public BookSelection Selection { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime? NominationSubmittedAt { get; set; }
    public DateTime? VoteSubmittedAt { get; set; }

    public bool HasNominated => NominationSubmittedAt is not null;
    public bool HasVoted => VoteSubmittedAt is not null;
}

public class BookNomination
{
    public Guid Id { get; set; }
    public Guid SelectionId { get; set; }
    public BookSelection Selection { get; set; } = null!;
    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string? Justification { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Uma posição (1º, 2º ou 3º) da cédula de um participante.</summary>
public class Vote
{
    public const int BallotSize = 3;

    public Guid Id { get; set; }
    public Guid SelectionId { get; set; }
    public BookSelection Selection { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;

    /// <summary>1 = primeiro lugar (3 pontos), 2 = segundo (2 pontos), 3 = terceiro (1 ponto).</summary>
    public int Position { get; set; }

    public DateTime CreatedAt { get; set; }

    public static int PointsFor(int position) => position switch
    {
        1 => 3,
        2 => 2,
        3 => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(position))
    };
}

public class SelectionResult
{
    public Guid Id { get; set; }
    public Guid SelectionId { get; set; }
    public BookSelection Selection { get; set; } = null!;
    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int FirstPlaceVotes { get; set; }
    public int SecondPlaceVotes { get; set; }
    public int ThirdPlaceVotes { get; set; }
    public int TotalPoints { get; set; }
    public int FinalPosition { get; set; }
    public bool IsWinner { get; set; }

    /// <summary>Indica que a posição foi definida por sorteio (empate em todos os critérios).</summary>
    public bool DecidedByDraw { get; set; }
}
