using System.Net;
using System.Net.Http.Json;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Enums;
using ChoppBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Tests.Integration;

public class SelectionFlowTests : ApiTestBase
{
    private TestUser _admin = null!;
    private List<TestUser> _members = null!;
    private SelectionDetailDto _selection = null!;

    private TestUser M1 => _members[0];
    private TestUser M2 => _members[1];
    private TestUser M3 => _members[2];

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        (_admin, _members) = await CreateClubAsync(3);
        _selection = await CreateSelectionAsync(_admin, _members);
    }

    private string Url(string suffix = "") => $"/api/selections/{_selection.Id}{suffix}";

    private async Task NominateAllAsync()
    {
        await NominateOkAsync(M1, _selection.Id, "Livro A1", "Livro A2", "Livro A3");
        await NominateOkAsync(M2, _selection.Id, "Livro B1", "Livro B2", "Livro B3");
        await NominateOkAsync(M3, _selection.Id, "Livro C1", "Livro C2", "Livro C3");
    }

    private async Task<Dictionary<string, Guid>> StartVotingAsync()
    {
        await NominateAllAsync();
        await EnsureSuccess(await PostAsync(_admin, Url("/start-voting")));
        var options = await OptionsAsync(M1, _selection.Id);
        return options.ToDictionary(o => o.Book.Title, o => o.Book.Id);
    }

    // ---------------------------------------------------------------- Indicações

    [Fact]
    public async Task Indicar_menos_ou_mais_de_tres_livros_e_rejeitado()
    {
        await AssertProblem(await NominateAsync(M1, _selection.Id, Book("A"), Book("B")), HttpStatusCode.BadRequest);
        await AssertProblem(await NominateAsync(M1, _selection.Id, Book("A"), Book("B"), Book("C"), Book("D")),
            HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Indicar_o_mesmo_livro_duas_vezes_e_rejeitado_mesmo_com_grafia_diferente()
    {
        var response = await NominateAsync(M1, _selection.Id, Book("O Cortiço"), Book("o cortico"), Book("Outro"));
        await AssertProblem(response, HttpStatusCode.UnprocessableEntity, "duplicate_nomination");
    }

    [Fact]
    public async Task Livros_fora_do_limite_de_paginas_sao_rejeitados()
    {
        await AssertProblem(await NominateAsync(M1, _selection.Id, Book("Curto", 120), Book("B"), Book("C")),
            HttpStatusCode.UnprocessableEntity, "page_limit");
        await AssertProblem(await NominateAsync(M1, _selection.Id, Book("Longo", 800), Book("B"), Book("C")),
            HttpStatusCode.UnprocessableEntity, "page_limit");
    }

    [Fact]
    public async Task Nao_participante_nao_pode_indicar()
    {
        var outsider = await RegisterAsync("Visitante");
        await AssertProblem(await NominateAsync(outsider, _selection.Id, Book("A"), Book("B"), Book("C")),
            HttpStatusCode.UnprocessableEntity, "not_participant");
    }

    [Fact]
    public async Task Indicacoes_ficam_ocultas_ate_a_votacao()
    {
        await NominateOkAsync(M1, _selection.Id, "A", "B", "C");
        await AssertProblem(await M2.Client.GetAsync(Url("/nominations")), HttpStatusCode.Forbidden);
        await AssertProblem(await M2.Client.GetAsync(Url("/voting-options")), HttpStatusCode.Forbidden);

        // O próprio usuário vê apenas as suas.
        var mine = await GetAsync<MyNominationsDto>(M2, Url("/nominations/me"));
        Assert.Empty(mine.Items);
    }

    [Fact]
    public async Task Indicacoes_duplicadas_entre_participantes_sao_consolidadas()
    {
        await NominateOkAsync(M1, _selection.Id, "Compartilhado", "A2", "A3");
        await NominateOkAsync(M2, _selection.Id, "COMPARTILHADO", "B2", "B3");
        await NominateOkAsync(M3, _selection.Id, "C1", "C2", "C3");
        await EnsureSuccess(await PostAsync(_admin, Url("/start-voting")));

        var all = await GetAsync<List<NominationOptionDto>>(M3, Url("/nominations"));
        Assert.Equal(8, all.Count);
        var shared = all.Single(o => o.Book.Title == "Compartilhado");
        Assert.Equal(2, shared.NominationCount);
        Assert.Null(shared.Nominators); // nomes revelados apenas no resultado

        var optionsM1 = await OptionsAsync(M1, _selection.Id);
        Assert.False(optionsM1.Single(o => o.Book.Title == "Compartilhado").IsEligible);
        var optionsM3 = await OptionsAsync(M3, _selection.Id);
        Assert.True(optionsM3.Single(o => o.Book.Title == "Compartilhado").IsEligible);
    }

    [Fact]
    public async Task Progresso_acompanha_quem_indicou_e_muda_estado()
    {
        await NominateOkAsync(M1, _selection.Id, "A1", "A2", "A3");
        var detail = await GetAsync<SelectionDetailDto>(M2, Url());
        Assert.Equal(1, detail.Progress.Nominated);
        Assert.Equal(SelectionStatus.AwaitingNominations, detail.Status);

        await NominateOkAsync(M2, _selection.Id, "B1", "B2", "B3");
        await NominateOkAsync(M3, _selection.Id, "C1", "C2", "C3");
        detail = await GetAsync<SelectionDetailDto>(_admin, Url());
        Assert.Equal(SelectionStatus.NominationsCompleted, detail.Status);
        Assert.Contains("startVoting", detail.Viewer.AvailableActions);
    }

    // ---------------------------------------------------------------- Início da votação

    [Fact]
    public async Task Nao_inicia_votacao_antes_de_todos_indicarem()
    {
        await NominateOkAsync(M1, _selection.Id, "A1", "A2", "A3");
        await AssertProblem(await PostAsync(_admin, Url("/start-voting")), HttpStatusCode.UnprocessableEntity,
            "invalid_transition");
    }

    [Fact]
    public async Task Apenas_o_criador_ou_admin_conduz_a_selecao()
    {
        await NominateAllAsync();
        await AssertProblem(await PostAsync(M1, Url("/start-voting")), HttpStatusCode.Forbidden);
        await AssertProblem(await PostAsync(M1, Url("/cancel")), HttpStatusCode.Forbidden);
        await AssertProblem(await PostAsync(M1, Url("/finish")), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Opcoes_insuficientes_impedem_inicio_e_permitem_reabrir()
    {
        // Seleção com dois participantes que indicam o mesmo livro: cada um fica com só 2 opções.
        await EnsureSuccess(await PostAsync(_admin, Url("/cancel")));
        var small = await CreateSelectionAsync(_admin, [M1, M2]);
        await NominateOkAsync(M1, small.Id, "Igual", "A2", "A3");
        await NominateOkAsync(M2, small.Id, "Igual", "B2", "B3");

        var detail = await GetAsync<SelectionDetailDto>(_admin, $"/api/selections/{small.Id}");
        Assert.Equal(2, detail.Viewer.ParticipantsWithoutEnoughOptions.Count);

        await AssertProblem(await PostAsync(_admin, $"/api/selections/{small.Id}/start-voting"),
            HttpStatusCode.UnprocessableEntity, "insufficient_options");

        await EnsureSuccess(await PostAsync(_admin, $"/api/selections/{small.Id}/reopen-nominations"));
        detail = await GetAsync<SelectionDetailDto>(_admin, $"/api/selections/{small.Id}");
        Assert.Equal(SelectionStatus.AwaitingNominations, detail.Status);
        Assert.Equal(0, detail.Progress.Nominated);

        await NominateOkAsync(M2, small.Id, "B1", "B2", "B3");
        await NominateOkAsync(M1, small.Id, "Igual", "A2", "A3");
        await EnsureSuccess(await PostAsync(_admin, $"/api/selections/{small.Id}/start-voting"));
    }

    [Fact]
    public async Task Indicacoes_sao_bloqueadas_apos_inicio_da_votacao()
    {
        await StartVotingAsync();
        await AssertProblem(await NominateAsync(M1, _selection.Id, Book("X"), Book("Y"), Book("Z")),
            HttpStatusCode.UnprocessableEntity, "nominations_closed");
    }

    [Fact]
    public async Task Nao_permite_duas_selecoes_ativas()
    {
        var request = new CreateSelectionRequest("Outra", 1, 2027, [M1.Id, M2.Id], null, null, null, null, null);
        await AssertProblem(await _admin.Client.PostAsJsonAsync("/api/selections", request, Json),
            HttpStatusCode.UnprocessableEntity, "active_selection_exists");
    }

    // ---------------------------------------------------------------- Votação

    [Fact]
    public async Task Nao_permite_votar_no_proprio_livro()
    {
        var b = await StartVotingAsync();
        await AssertProblem(await VoteAsync(M1, _selection.Id, (b["Livro A1"], 1), (b["Livro B1"], 2), (b["Livro C1"], 3)),
            HttpStatusCode.UnprocessableEntity, "own_nomination");
    }

    [Fact]
    public async Task Nao_permite_repetir_livro_na_cedula()
    {
        var b = await StartVotingAsync();
        await AssertProblem(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro B1"], 2), (b["Livro C1"], 3)),
            HttpStatusCode.UnprocessableEntity, "duplicate_vote");
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(1, 2, 4)]
    [InlineData(0, 1, 2)]
    [InlineData(3, 3, 3)]
    public async Task Rejeita_posicoes_invalidas(int p1, int p2, int p3)
    {
        var b = await StartVotingAsync();
        await AssertProblem(await VoteAsync(M1, _selection.Id, (b["Livro B1"], p1), (b["Livro B2"], p2), (b["Livro C1"], p3)),
            HttpStatusCode.UnprocessableEntity, "invalid_positions");
    }

    [Fact]
    public async Task Rejeita_cedula_incompleta()
    {
        var b = await StartVotingAsync();
        await AssertProblem(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro B2"], 2)),
            HttpStatusCode.UnprocessableEntity, "invalid_ballot");
    }

    [Fact]
    public async Task Voto_pode_ser_alterado_enquanto_aberta_e_nao_apos_encerramento()
    {
        var b = await StartVotingAsync();
        await EnsureSuccess(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro B2"], 2), (b["Livro C1"], 3)));
        await EnsureSuccess(await VoteAsync(M1, _selection.Id, (b["Livro C1"], 1), (b["Livro B2"], 2), (b["Livro B1"], 3)));

        var mine = await GetAsync<MyVoteDto>(M1, Url("/votes/me"));
        Assert.Equal(b["Livro C1"], mine.Votes.Single(v => v.Position == 1).BookId);
        Assert.True(mine.CanEdit);

        await EnsureSuccess(await VoteAsync(M2, _selection.Id, (b["Livro A1"], 1), (b["Livro C2"], 2), (b["Livro C1"], 3)));
        await EnsureSuccess(await VoteAsync(M3, _selection.Id, (b["Livro A1"], 1), (b["Livro B1"], 2), (b["Livro A2"], 3)));

        var detail = await GetAsync<SelectionDetailDto>(_admin, Url());
        Assert.Equal(SelectionStatus.VotingCompleted, detail.Status);
        Assert.Contains("finish", detail.Viewer.AvailableActions);

        await AssertProblem(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro B2"], 2), (b["Livro C1"], 3)),
            HttpStatusCode.UnprocessableEntity, "voting_closed");
    }

    [Fact]
    public async Task Resultado_nao_pode_ser_acessado_antes_da_revelacao()
    {
        var b = await StartVotingAsync();
        await EnsureSuccess(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro B2"], 2), (b["Livro C1"], 3)));

        await AssertProblem(await M1.Client.GetAsync(Url("/results")), HttpStatusCode.Forbidden);
        await AssertProblem(await _admin.Client.GetAsync(Url("/results")), HttpStatusCode.Forbidden);
        // Finalizar antes de todos votarem também não é permitido.
        await AssertProblem(await PostAsync(_admin, Url("/finish")), HttpStatusCode.UnprocessableEntity, "invalid_transition");
    }

    [Fact]
    public async Task Fluxo_completo_calcula_resultado_e_e_idempotente()
    {
        var b = await StartVotingAsync();
        await EnsureSuccess(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro C1"], 2), (b["Livro B2"], 3)));
        await EnsureSuccess(await VoteAsync(M2, _selection.Id, (b["Livro C1"], 1), (b["Livro A1"], 2), (b["Livro A2"], 3)));
        await EnsureSuccess(await VoteAsync(M3, _selection.Id, (b["Livro B1"], 1), (b["Livro A1"], 2), (b["Livro B3"], 3)));

        var finish = await _admin.Client.PostAsync(Url("/finish"), null);
        await EnsureSuccess(finish);
        var results = (await finish.Content.ReadFromJsonAsync<SelectionResultsDto>(Json))!;

        Assert.Equal("Livro B1", results.Winner.Book.Title);
        Assert.Equal(6, results.Winner.TotalPoints);
        Assert.Equal(2, results.Winner.FirstPlaceVotes);
        Assert.Equal(18, results.TotalPoints);
        Assert.Equal(3, results.BallotsCount);
        Assert.Equal(9, results.Ranking.Count);
        Assert.Equal(new[] { 6, 5, 4 }, results.Ranking.Take(3).Select(r => r.TotalPoints));
        Assert.Equal(33.3, results.Winner.PointsPercentage);
        Assert.Equal(M2.Id, Assert.Single(results.Winner.Nominators).Id);

        // Segunda chamada retorna exatamente o mesmo resultado.
        var again = (await (await _admin.Client.PostAsync(Url("/finish"), null)).Content.ReadFromJsonAsync<SelectionResultsDto>(Json))!;
        Assert.Equal(results.Ranking.Select(r => r.Book.Id), again.Ranking.Select(r => r.Book.Id));

        var viaGet = await GetAsync<SelectionResultsDto>(M1, Url("/results"));
        Assert.Equal(results.Winner.Book.Id, viaGet.Winner.Book.Id);

        // Após a finalização nada pode ser alterado.
        await AssertProblem(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro C1"], 2), (b["Livro B2"], 3)),
            HttpStatusCode.UnprocessableEntity, "voting_closed");
        await AssertProblem(await PostAsync(_admin, Url("/cancel")), HttpStatusCode.UnprocessableEntity, "invalid_transition");

        // Nomes de quem indicou passam a ser visíveis.
        var nominations = await GetAsync<List<NominationOptionDto>>(M1, Url("/nominations"));
        Assert.All(nominations, n => Assert.NotNull(n.Nominators));

        // Estante e estatísticas refletem a leitura escolhida.
        var shelf = await GetAsync<List<BookshelfEntryDto>>(M1, "/api/bookshelf");
        Assert.Equal("Livro B1", Assert.Single(shelf).Book.Title);
        var stats = await GetAsync<StatisticsDto>(M1, "/api/statistics");
        Assert.Equal(1, stats.TotalSelectedBooks);
        Assert.Equal(9, stats.TotalNominations);
        Assert.Equal(3, stats.TotalVotes);
    }

    [Fact]
    public async Task Finalizacao_simultanea_produz_um_unico_resultado()
    {
        var b = await StartVotingAsync();
        // Empate total entre B1 e C1 força o uso de sorteio.
        await EnsureSuccess(await VoteAsync(M1, _selection.Id, (b["Livro B1"], 1), (b["Livro C1"], 2), (b["Livro B2"], 3)));
        await EnsureSuccess(await VoteAsync(M2, _selection.Id, (b["Livro C1"], 1), (b["Livro A1"], 2), (b["Livro A2"], 3)));
        await EnsureSuccess(await VoteAsync(M3, _selection.Id, (b["Livro A3"], 1), (b["Livro B1"], 2), (b["Livro B2"], 3)));

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _admin.Client.PostAsync(Url("/finish"), null)));
        foreach (var r in responses) await EnsureSuccess(r);

        var results = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<SelectionResultsDto>(Json)));
        var winnerIds = results.Select(r => r!.Winner.Book.Id).Distinct().ToList();
        Assert.Single(winnerIds);
        Assert.True(results[0]!.TieBrokenByDraw);

        await Factory.WithDbAsync(async db =>
        {
            Assert.Equal(9, await db.SelectionResults.CountAsync(r => r.SelectionId == _selection.Id));
            Assert.Equal(1, await db.SelectionResults.CountAsync(r => r.SelectionId == _selection.Id && r.IsWinner));
        });
    }

    [Fact]
    public async Task Opcoes_de_voto_nao_expoem_pontuacao_nem_votos_alheios()
    {
        var b = await StartVotingAsync();
        await EnsureSuccess(await VoteAsync(M2, _selection.Id, (b["Livro A1"], 1), (b["Livro C2"], 2), (b["Livro C1"], 3)));

        var raw = await M1.Client.GetStringAsync(Url("/voting-options"));
        Assert.DoesNotContain("points", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("votes", raw, StringComparison.OrdinalIgnoreCase);

        var mine = await GetAsync<MyVoteDto>(M1, Url("/votes/me"));
        Assert.Empty(mine.Votes);
    }
}
