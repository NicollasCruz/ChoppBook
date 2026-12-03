using System.Net;
using System.Net.Http.Json;
using ChoppBook.Application.Dtos;
using ChoppBook.Tests.Infrastructure;

namespace ChoppBook.Tests.Integration;

public class BookReviewFlowTests : ApiTestBase
{
    private TestUser _admin = null!;
    private List<TestUser> _members = null!;

    private TestUser M1 => _members[0];
    private TestUser M2 => _members[1];
    private TestUser M3 => _members[2];

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        (_admin, _members) = await CreateClubAsync(3);
    }

    /// <summary>Executa uma seleção completa e retorna o resultado (vencedor = livro lido pelo clube).</summary>
    private async Task<SelectionResultsDto> FinishSelectionAsync(string prefix)
    {
        var selection = await CreateSelectionAsync(_admin, _members);
        await NominateOkAsync(M1, selection.Id, $"{prefix} A1", $"{prefix} A2", $"{prefix} A3");
        await NominateOkAsync(M2, selection.Id, $"{prefix} B1", $"{prefix} B2", $"{prefix} B3");
        await NominateOkAsync(M3, selection.Id, $"{prefix} C1", $"{prefix} C2", $"{prefix} C3");
        await EnsureSuccess(await PostAsync(_admin, $"/api/selections/{selection.Id}/start-voting"));

        foreach (var member in _members)
        {
            var eligible = (await OptionsAsync(member, selection.Id)).Where(o => o.IsEligible)
                .OrderBy(o => o.Book.Title).Take(3).ToList();
            await EnsureSuccess(await VoteAsync(member, selection.Id,
                eligible.Select((o, i) => (o.Book.Id, i + 1)).ToArray()));
        }

        var finish = await _admin.Client.PostAsync($"/api/selections/{selection.Id}/finish", null);
        await EnsureSuccess(finish);
        return (await finish.Content.ReadFromJsonAsync<SelectionResultsDto>(Json))!;
    }

    private static Task<HttpResponseMessage> ReviewAsync(TestUser user, Guid bookId, int rating, string? comment = null) =>
        user.Client.PutAsJsonAsync($"/api/books/{bookId}/reviews/me", new SubmitReviewRequest(rating, comment), Json);

    [Fact]
    public async Task So_livros_lidos_pelo_clube_podem_ser_avaliados()
    {
        var results = await FinishSelectionAsync("Livro");
        var notWinner = results.Ranking.First(r => !r.IsWinner).Book.Id;

        await AssertProblem(await ReviewAsync(M1, notWinner, 5), HttpStatusCode.UnprocessableEntity, "book_not_read");
        await AssertProblem(await ReviewAsync(M1, Guid.NewGuid(), 5), HttpStatusCode.NotFound);

        var page = await GetAsync<BookReviewsDto>(M1, $"/api/books/{notWinner}/reviews");
        Assert.False(page.CanReview);
        Assert.Empty(page.Readings);
    }

    [Fact]
    public async Task Avaliacao_e_unica_por_membro_e_define_a_nota_geral()
    {
        var winner = (await FinishSelectionAsync("Livro")).Winner.Book.Id;

        await EnsureSuccess(await ReviewAsync(M1, winner, 3, "Bom"));
        await EnsureSuccess(await ReviewAsync(M1, winner, 5, "  Mudei de ideia: excelente!  ")); // atualiza
        await EnsureSuccess(await ReviewAsync(M2, winner, 4));
        // Quem não participou da seleção também leu o livro do mês e pode avaliar.
        await EnsureSuccess(await ReviewAsync(_admin, winner, 2));

        var page = await GetAsync<BookReviewsDto>(M1, $"/api/books/{winner}/reviews");
        Assert.True(page.CanReview);
        Assert.Single(page.Readings);
        Assert.Equal(3, page.Summary.Count);
        Assert.Equal(3.7, page.Summary.Average); // (5 + 4 + 2) / 3
        Assert.Equal([0, 1, 0, 1, 1], page.Summary.Distribution);
        Assert.Equal(1, page.RankingPosition);
        Assert.NotNull(page.MyReview);
        Assert.Equal(5, page.MyReview!.Rating);
        Assert.Equal("Mudei de ideia: excelente!", page.MyReview.Comment);
        Assert.Single(page.Reviews, r => r.User.Id == M1.Id);

        var shelf = await GetAsync<List<BookshelfEntryDto>>(M3, "/api/bookshelf");
        Assert.Equal(3.7, shelf.Single().AverageRating);
        Assert.Equal(3, shelf.Single().ReviewCount);
    }

    [Fact]
    public async Task Ranking_ordena_os_livros_lidos_pela_nota_geral()
    {
        var first = (await FinishSelectionAsync("Primeira")).Winner.Book.Id;
        var second = (await FinishSelectionAsync("Segunda")).Winner.Book.Id;
        var third = (await FinishSelectionAsync("Terceira")).Winner.Book.Id;

        await EnsureSuccess(await ReviewAsync(M1, first, 3));
        await EnsureSuccess(await ReviewAsync(M2, first, 4)); // 3,5
        await EnsureSuccess(await ReviewAsync(M1, second, 5));
        await EnsureSuccess(await ReviewAsync(M2, second, 4)); // 4,5

        var ranking = await GetAsync<List<BookRankingEntryDto>>(M1, "/api/books/ranking");
        Assert.Equal([second, first, third], ranking.Select(r => r.Book.Id));
        Assert.Equal([1, 2, (int?)null], ranking.Select(r => r.Position));
        Assert.Equal(4.5, ranking[0].AverageRating);
        Assert.Equal(5, ranking[0].MyRating);
        Assert.Null(ranking[2].AverageRating);
        Assert.Equal(0, ranking[2].ReviewCount);

        var page = await GetAsync<BookReviewsDto>(M3, $"/api/books/{first}/reviews");
        Assert.Equal(2, page.RankingPosition);
        Assert.Equal(2, page.RankedBooks);
    }

    [Fact]
    public async Task Nota_invalida_e_rejeitada()
    {
        var winner = (await FinishSelectionAsync("Livro")).Winner.Book.Id;
        await AssertProblem(await ReviewAsync(M1, winner, 0), HttpStatusCode.BadRequest);
        await AssertProblem(await ReviewAsync(M1, winner, 6), HttpStatusCode.BadRequest);
        await AssertProblem(await ReviewAsync(M1, winner, 4, new string('x', 2001)), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Somente_o_autor_ou_um_admin_remove_uma_avaliacao()
    {
        var winner = (await FinishSelectionAsync("Livro")).Winner.Book.Id;
        await EnsureSuccess(await ReviewAsync(M1, winner, 1, "Comentário ofensivo"));
        await EnsureSuccess(await ReviewAsync(M2, winner, 4));

        var reviews = (await GetAsync<BookReviewsDto>(M3, $"/api/books/{winner}/reviews")).Reviews;
        var m1Review = reviews.Single(r => r.User.Id == M1.Id);
        Assert.False(m1Review.CanDelete);

        await AssertProblem(await M3.Client.DeleteAsync($"/api/books/{winner}/reviews/{m1Review.Id}"), HttpStatusCode.Forbidden);
        await EnsureSuccess(await _admin.Client.DeleteAsync($"/api/books/{winner}/reviews/{m1Review.Id}"));

        await EnsureSuccess(await M2.Client.DeleteAsync($"/api/books/{winner}/reviews/me"));
        await AssertProblem(await M2.Client.DeleteAsync($"/api/books/{winner}/reviews/me"), HttpStatusCode.NotFound);

        var page = await GetAsync<BookReviewsDto>(M3, $"/api/books/{winner}/reviews");
        Assert.Equal(0, page.Summary.Count);
        Assert.Null(page.Summary.Average);
        Assert.Null(page.RankingPosition);
    }

    [Fact]
    public async Task Avaliacoes_exigem_autenticacao()
    {
        var client = Anonymous();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/books/ranking")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync($"/api/books/{Guid.NewGuid()}/reviews/me", new SubmitReviewRequest(5, null), Json)).StatusCode);
    }
}
