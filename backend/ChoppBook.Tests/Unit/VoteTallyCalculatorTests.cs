using ChoppBook.Domain.Common;
using ChoppBook.Domain.Services;

namespace ChoppBook.Tests.Unit;

public class VoteTallyCalculatorTests
{
    private sealed class FixedRandom(params int[] values) : IRandomSource
    {
        private int _index;
        public int Calls => _index;
        public int Next(int maxExclusive) => values.Length == 0 ? 0 : values[_index++ % values.Length] % maxExclusive;
    }

    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = Guid.Parse("00000000-0000-0000-0000-00000000000c");
    private static readonly Guid D = Guid.Parse("00000000-0000-0000-0000-00000000000d");

    private static IEnumerable<BallotEntry> Ballot(Guid first, Guid second, Guid third) =>
        [new(first, 1), new(second, 2), new(third, 3)];

    [Fact]
    public void Calcula_pontuacao_3_2_1()
    {
        var votes = Ballot(A, B, C).Concat(Ballot(A, C, B)).Concat(Ballot(B, A, D));

        var result = VoteTallyCalculator.Calculate([A, B, C, D], votes, new FixedRandom());

        var a = result.Single(r => r.BookId == A);
        Assert.Equal((2, 1, 0, 8), (a.FirstPlaceVotes, a.SecondPlaceVotes, a.ThirdPlaceVotes, a.TotalPoints));
        Assert.Equal(3 + 2 + 1, result.Single(r => r.BookId == B).TotalPoints);
        Assert.Equal(2 + 1, result.Single(r => r.BookId == C).TotalPoints);
        Assert.Equal(1, result.Single(r => r.BookId == D).TotalPoints);
        Assert.True(a.IsWinner);
        Assert.Equal(new[] { A, B, C, D }, result.Select(r => r.BookId));
        Assert.Equal(new[] { 1, 2, 3, 4 }, result.Select(r => r.FinalPosition));
        // Cada cédula distribui exatamente seis pontos.
        Assert.Equal(3 * 6, result.Sum(r => r.TotalPoints));
    }

    [Fact]
    public void Livros_sem_votos_entram_no_ranking_com_zero_pontos()
    {
        var result = VoteTallyCalculator.Calculate([A, B, C, D], Ballot(A, B, C), new FixedRandom());
        var d = result.Single(r => r.BookId == D);
        Assert.Equal(0, d.TotalPoints);
        Assert.Equal(4, d.FinalPosition);
    }

    [Fact]
    public void Desempata_por_votos_em_primeiro_lugar()
    {
        // A: 1º + 3º = 4; B: 2º + 2º = 4; C: 3º + 1º = 4.
        List<BallotEntry> votes = [new(A, 1), new(B, 2), new(C, 3), new(C, 1), new(B, 2), new(A, 3)];

        var result = VoteTallyCalculator.Calculate([A, B, C], votes, new FixedRandom());

        Assert.All(result, r => Assert.Equal(4, r.TotalPoints));
        // A e C: 1 voto em 1º e 1 em 3º; B: 2 votos em 2º. A e C vencem B no 1º critério.
        Assert.Equal(B, result.Last().BookId);
    }

    [Fact]
    public void Desempata_por_votos_em_segundo_lugar()
    {
        // A: 1º,2º,3º,3º = 3+2+1+1 = 7 ; B: 1º,2º,2º = 3+2+2 = 7 (1 primeiro cada). B tem mais 2º.
        var votes = new List<BallotEntry>
        {
            new(A, 1), new(A, 2), new(A, 3), new(A, 3),
            new(B, 1), new(B, 2), new(B, 2)
        };

        var result = VoteTallyCalculator.Calculate([A, B], votes, new FixedRandom());

        Assert.Equal(7, result[0].TotalPoints);
        Assert.Equal(7, result[1].TotalPoints);
        Assert.Equal(B, result[0].BookId);
        Assert.False(result[0].DecidedByDraw);
    }

    [Fact]
    public void Desempata_por_votos_em_terceiro_lugar_quando_aplicavel()
    {
        // Com pontos, 1º e 2º iguais, o 3º também fica igual matematicamente;
        // logo empate total => sorteio. Verifica que o critério de 3º não quebra a ordenação.
        var votes = new List<BallotEntry> { new(A, 1), new(A, 3), new(B, 1), new(B, 3) };
        var random = new FixedRandom(0);

        var result = VoteTallyCalculator.Calculate([A, B], votes, random);

        Assert.All(result, r => Assert.True(r.DecidedByDraw));
        Assert.Equal(1, random.Calls);
    }

    [Fact]
    public void Empate_total_e_decidido_por_sorteio_e_marcado()
    {
        var votes = Ballot(A, C, D).Concat(Ballot(B, D, C));

        var first = VoteTallyCalculator.Calculate([A, B, C, D], votes, new FixedRandom(0, 0, 0));
        var second = VoteTallyCalculator.Calculate([A, B, C, D], votes, new FixedRandom(1, 1, 1));

        Assert.True(first[0].DecidedByDraw);
        Assert.True(first[0].IsWinner);
        Assert.Single(first, r => r.IsWinner);
        // Fontes aleatórias diferentes podem produzir vencedores diferentes entre A e B.
        Assert.Contains(first[0].BookId, new[] { A, B });
        Assert.Contains(second[0].BookId, new[] { A, B });
        Assert.NotEqual(first[0].BookId, second[0].BookId);
    }

    [Fact]
    public void Sem_empate_nao_usa_sorteio()
    {
        var random = new FixedRandom(0);
        var result = VoteTallyCalculator.Calculate([A, B, C], Ballot(A, B, C), random);
        Assert.Equal(0, random.Calls);
        Assert.DoesNotContain(result, r => r.DecidedByDraw);
    }

    [Fact]
    public void Voto_para_livro_que_nao_e_opcao_e_rejeitado()
    {
        Assert.Throws<DomainException>(() =>
            VoteTallyCalculator.Calculate([A, B, C], Ballot(A, B, D), new FixedRandom()));
    }
}
