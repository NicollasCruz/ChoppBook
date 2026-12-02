using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;

namespace ChoppBook.Domain.Services;

public sealed record BallotEntry(Guid BookId, int Position);

public sealed record TallyEntry(
    Guid BookId,
    int FirstPlaceVotes,
    int SecondPlaceVotes,
    int ThirdPlaceVotes,
    int TotalPoints,
    int FinalPosition,
    bool IsWinner,
    bool DecidedByDraw);

/// <summary>
/// Apuração: Pontuação = 1º×3 + 2º×2 + 3º×1.
/// Desempate: mais votos em 1º, depois em 2º, depois em 3º e, por fim, sorteio.
/// </summary>
public static class VoteTallyCalculator
{
    public static IReadOnlyList<TallyEntry> Calculate(
        IEnumerable<Guid> optionBookIds,
        IEnumerable<BallotEntry> votes,
        IRandomSource random)
    {
        var counts = optionBookIds.Distinct().ToDictionary(id => id, _ => new int[3]);

        foreach (var vote in votes)
        {
            if (!counts.TryGetValue(vote.BookId, out var bookCounts))
                throw new DomainException("invalid_vote", "Voto registrado para um livro que não é opção desta seleção.");
            if (vote.Position is < 1 or > Vote.BallotSize)
                throw new DomainException("invalid_vote", "Posição de voto inválida.");
            bookCounts[vote.Position - 1]++;
        }

        var scored = counts
            .Select(kv => new
            {
                BookId = kv.Key,
                First = kv.Value[0],
                Second = kv.Value[1],
                Third = kv.Value[2],
                Points = kv.Value[0] * 3 + kv.Value[1] * 2 + kv.Value[2]
            })
            .ToList();

        // Agrupa livros empatados em todos os critérios objetivos; a ordem dentro do grupo é sorteada.
        var groups = scored
            .GroupBy(s => (s.Points, s.First, s.Second, s.Third))
            .OrderByDescending(g => g.Key.Points)
            .ThenByDescending(g => g.Key.First)
            .ThenByDescending(g => g.Key.Second)
            .ThenByDescending(g => g.Key.Third)
            .ToList();

        var result = new List<TallyEntry>(scored.Count);
        var position = 1;

        foreach (var group in groups)
        {
            // Ordenação estável antes do sorteio para que o resultado dependa apenas da fonte aleatória.
            var members = group.OrderBy(m => m.BookId).ToList();
            var drawn = members.Count > 1;
            if (drawn) Shuffle(members, random);

            foreach (var m in members)
            {
                result.Add(new TallyEntry(m.BookId, m.First, m.Second, m.Third, m.Points, position,
                    IsWinner: position == 1, DecidedByDraw: drawn));
                position++;
            }
        }

        return result;
    }

    private static void Shuffle<T>(IList<T> list, IRandomSource random)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
