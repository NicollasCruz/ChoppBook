using ChoppBook.Application.Services;
using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;

namespace ChoppBook.Tests.Unit;

public class BookReviewTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void Nota_fora_de_1_a_5_e_rejeitada(int rating)
    {
        var ex = Assert.Throws<DomainException>(() => BookReview.Create(Guid.NewGuid(), Guid.NewGuid(), rating, null, Now));
        Assert.Equal("invalid_rating", ex.Code);
    }

    [Fact]
    public void Comentario_e_aparado_e_vazio_vira_nulo()
    {
        var review = BookReview.Create(Guid.NewGuid(), Guid.NewGuid(), 4, "  Ótimo!  ", Now);
        Assert.Equal("Ótimo!", review.Comment);

        review.Update(5, "   ", Now.AddDays(1));
        Assert.Null(review.Comment);
        Assert.Equal(5, review.Rating);
        Assert.Equal(Now, review.CreatedAt);
        Assert.Equal(Now.AddDays(1), review.UpdatedAt);
    }

    [Fact]
    public void Comentario_longo_demais_e_rejeitado()
    {
        var ex = Assert.Throws<DomainException>(() =>
            BookReview.Create(Guid.NewGuid(), Guid.NewGuid(), 3, new string('a', BookReview.MaxCommentLength + 1), Now));
        Assert.Equal("comment_too_long", ex.Code);
    }

    [Fact]
    public void Ranking_ordena_por_media_desempata_por_quantidade_e_empates_dividem_a_posicao()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid(), d = Guid.NewGuid(), e = Guid.NewGuid(),
            unrated = Guid.NewGuid();
        var stats = new Dictionary<Guid, BookReviewService.RatingStats>
        {
            [a] = new(4.0, 2),
            [b] = new(4.5, 2),
            [c] = new(4.0, 5), // mesma média de "a", mais avaliações
            [d] = new(4.0, 2), // empate total com "a"
            [e] = new(2.0, 10)
        };

        var positions = BookReviewService.ComputePositions([a, b, c, d, e, unrated], stats);

        Assert.Equal(1, positions[b]);
        Assert.Equal(2, positions[c]);
        Assert.Equal(3, positions[a]);
        Assert.Equal(3, positions[d]);
        Assert.Equal(5, positions[e]);
        Assert.False(positions.ContainsKey(unrated));
    }
}
