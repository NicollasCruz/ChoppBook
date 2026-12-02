using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using ChoppBook.Domain.Services;

namespace ChoppBook.Tests.Unit;

public class BookSelectionTests
{
    private sealed class ZeroRandom : IRandomSource
    {
        public int Next(int maxExclusive) => 0;
    }

    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly Guid _u1 = Guid.NewGuid(), _u2 = Guid.NewGuid(), _u3 = Guid.NewGuid();

    private static Book NewBook(string title, int pages = 250) => Book.Create(title, "Autor", pages, null, null, null, Now);

    private BookSelection NewSelection(params Guid[] participants) =>
        BookSelection.Create("Teste", 12, 2026, 200, 300, participants.Length == 0 ? [_u1, _u2, _u3] : participants,
            _u1, null, null, null, Now);

    private static List<NominationInput> Inputs(params Book[] books) => books.Select(b => new NominationInput(b, null)).ToList();

    private static string Code(Action action) => Assert.Throws<DomainException>(action).Code;

    [Fact]
    public void Criacao_exige_ao_menos_dois_participantes_e_limites_validos()
    {
        Assert.Equal("invalid_participants", Code(() => BookSelection.Create("X", 1, 2026, 200, 300, [_u1], _u1, null, null, null, Now)));
        Assert.Equal("invalid_page_range", Code(() => BookSelection.Create("X", 1, 2026, 300, 200, [_u1, _u2], _u1, null, null, null, Now)));
        Assert.Equal("invalid_month", Code(() => BookSelection.Create("X", 13, 2026, 200, 300, [_u1, _u2], _u1, null, null, null, Now)));
        Assert.Equal("invalid_deadline", Code(() => BookSelection.Create("X", 1, 2026, 200, 300, [_u1, _u2], _u1, Now.AddDays(-1), null, null, Now)));
    }

    [Fact]
    public void Participante_deve_indicar_exatamente_tres_livros()
    {
        var s = NewSelection();
        Assert.Equal("invalid_nomination_count", Code(() => s.ReplaceNominations(_u1, Inputs(NewBook("A"), NewBook("B")), Now)));
        Assert.Equal("invalid_nomination_count", Code(() =>
            s.ReplaceNominations(_u1, Inputs(NewBook("A"), NewBook("B"), NewBook("C"), NewBook("D")), Now)));
    }

    [Fact]
    public void Tres_livros_devem_ser_diferentes()
    {
        var s = NewSelection();
        var a = NewBook("A");
        Assert.Equal("duplicate_nomination", Code(() => s.ReplaceNominations(_u1, Inputs(a, a, NewBook("B")), Now)));
    }

    [Theory]
    [InlineData(199)]
    [InlineData(301)]
    public void Livros_fora_do_limite_de_paginas_sao_rejeitados(int pages)
    {
        var s = NewSelection();
        Assert.Equal("page_limit", Code(() => s.ReplaceNominations(_u1, Inputs(NewBook("A", pages), NewBook("B"), NewBook("C")), Now)));
    }

    [Fact]
    public void Nao_participante_nao_pode_indicar()
    {
        var s = NewSelection();
        Assert.Equal("not_participant", Code(() => s.ReplaceNominations(Guid.NewGuid(), Inputs(NewBook("A"), NewBook("B"), NewBook("C")), Now)));
    }

    [Fact]
    public void Indicacoes_completas_mudam_estado_e_permitem_edicao()
    {
        var s = NewSelection(_u1, _u2);
        s.ReplaceNominations(_u1, Inputs(NewBook("A"), NewBook("B"), NewBook("C")), Now);
        Assert.Equal(SelectionStatus.AwaitingNominations, s.Status);

        s.ReplaceNominations(_u2, Inputs(NewBook("D"), NewBook("E"), NewBook("F")), Now);
        Assert.Equal(SelectionStatus.NominationsCompleted, s.Status);

        // Edição enquanto a fase ainda não foi encerrada.
        s.ReplaceNominations(_u2, Inputs(NewBook("G"), NewBook("E"), NewBook("F")), Now);
        Assert.Equal(3, s.Nominations.Count(n => n.UserId == _u2));
        Assert.Equal(SelectionStatus.NominationsCompleted, s.Status);
    }

    [Fact]
    public void Indicacoes_duplicadas_sao_consolidadas_mantendo_quem_indicou()
    {
        var s = NewSelection(_u1, _u2, _u3);
        var shared = NewBook("Compartilhado");
        s.ReplaceNominations(_u1, Inputs(shared, NewBook("B"), NewBook("C")), Now);
        s.ReplaceNominations(_u2, Inputs(shared, NewBook("E"), NewBook("F")), Now);

        var options = s.GetVotingOptions();
        Assert.Equal(5, options.Count);
        var option = options.Single(o => o.Book.Id == shared.Id);
        Assert.Equal(new[] { _u1, _u2 }.OrderBy(x => x), option.NominatorIds.OrderBy(x => x));
    }

    [Fact]
    public void Nao_inicia_votacao_antes_de_todos_indicarem()
    {
        var s = NewSelection(_u1, _u2);
        s.ReplaceNominations(_u1, Inputs(NewBook("A"), NewBook("B"), NewBook("C")), Now);
        Assert.Equal("invalid_transition", Code(() => s.StartVoting(Now)));
    }

    [Fact]
    public void Nao_inicia_votacao_sem_opcoes_elegiveis_suficientes_e_permite_reabrir()
    {
        var s = NewSelection(_u1, _u2);
        var a = NewBook("A");
        s.ReplaceNominations(_u1, Inputs(a, NewBook("B"), NewBook("C")), Now);
        s.ReplaceNominations(_u2, Inputs(a, NewBook("E"), NewBook("F")), Now);

        Assert.Equal(2, s.ParticipantsWithoutEnoughOptions().Count);
        Assert.Equal("insufficient_options", Code(() => s.StartVoting(Now)));

        s.ReopenNominations(null, Now);
        Assert.Equal(SelectionStatus.AwaitingNominations, s.Status);
        Assert.All(s.Participants, p => Assert.False(p.HasNominated));
    }

    private BookSelection SelectionInVoting(out Dictionary<Guid, List<Book>> nominated)
    {
        var s = NewSelection(_u1, _u2, _u3);
        nominated = new()
        {
            [_u1] = [NewBook("A1"), NewBook("A2"), NewBook("A3")],
            [_u2] = [NewBook("B1"), NewBook("B2"), NewBook("B3")],
            [_u3] = [NewBook("C1"), NewBook("C2"), NewBook("C3")]
        };
        foreach (var (user, books) in nominated) s.ReplaceNominations(user, Inputs(books.ToArray()), Now);
        s.StartVoting(Now);
        return s;
    }

    private static List<BallotEntry> Ballot(params Book[] books) => books.Select((b, i) => new BallotEntry(b.Id, i + 1)).ToList();

    [Fact]
    public void Regras_da_cedula_sao_validadas()
    {
        var s = SelectionInVoting(out var n);
        var b = n[_u2];

        Assert.Equal("own_nomination", Code(() => s.SubmitBallot(_u1, Ballot(n[_u1][0], b[0], b[1]), Now)));
        Assert.Equal("duplicate_vote", Code(() =>
            s.SubmitBallot(_u1, [new(b[0].Id, 1), new(b[0].Id, 2), new(b[1].Id, 3)], Now)));
        Assert.Equal("invalid_positions", Code(() =>
            s.SubmitBallot(_u1, [new(b[0].Id, 1), new(b[1].Id, 1), new(b[2].Id, 2)], Now)));
        Assert.Equal("invalid_positions", Code(() =>
            s.SubmitBallot(_u1, [new(b[0].Id, 1), new(b[1].Id, 2), new(b[2].Id, 4)], Now)));
        Assert.Equal("invalid_ballot", Code(() => s.SubmitBallot(_u1, Ballot(b[0], b[1]), Now)));
        Assert.Equal("invalid_option", Code(() => s.SubmitBallot(_u1, Ballot(b[0], b[1], NewBook("Fora")), Now)));
    }

    [Fact]
    public void Voto_pode_ser_alterado_enquanto_aberta_e_fecha_quando_todos_votam()
    {
        var s = SelectionInVoting(out var n);
        s.SubmitBallot(_u1, Ballot(n[_u2][0], n[_u2][1], n[_u3][0]), Now);
        s.SubmitBallot(_u1, Ballot(n[_u3][0], n[_u2][1], n[_u2][0]), Now);
        Assert.Equal(3, s.Votes.Count(v => v.UserId == _u1));

        s.SubmitBallot(_u2, Ballot(n[_u1][0], n[_u3][1], n[_u3][0]), Now);
        s.SubmitBallot(_u3, Ballot(n[_u1][0], n[_u2][1], n[_u2][0]), Now);
        Assert.Equal(SelectionStatus.VotingCompleted, s.Status);

        // Alteração após o encerramento.
        Assert.Equal("voting_closed", Code(() => s.SubmitBallot(_u1, Ballot(n[_u2][0], n[_u2][1], n[_u3][0]), Now)));
    }

    [Fact]
    public void Finalizacao_calcula_resultado_e_bloqueia_alteracoes()
    {
        var s = SelectionInVoting(out var n);
        Assert.Equal("invalid_transition", Code(() => s.Finish(new ZeroRandom(), Now)));

        s.SubmitBallot(_u1, Ballot(n[_u2][0], n[_u3][0], n[_u2][1]), Now);
        s.SubmitBallot(_u2, Ballot(n[_u3][0], n[_u1][0], n[_u1][1]), Now);
        s.SubmitBallot(_u3, Ballot(n[_u2][0], n[_u1][0], n[_u2][2]), Now);
        s.Finish(new ZeroRandom(), Now);

        Assert.Equal(SelectionStatus.Finished, s.Status);
        Assert.Equal(n[_u2][0].Id, s.WinnerBookId); // 3 + 3 = 6 pontos
        Assert.Equal(6, s.Results.Single(r => r.IsWinner).TotalPoints);
        Assert.Equal(9, s.Results.Count);
        Assert.Equal(18, s.Results.Sum(r => r.TotalPoints));

        Assert.Equal("voting_closed", Code(() => s.SubmitBallot(_u1, Ballot(n[_u2][0], n[_u3][0], n[_u2][1]), Now)));
        Assert.Equal("invalid_transition", Code(() => s.Finish(new ZeroRandom(), Now)));
        Assert.Equal("invalid_transition", Code(() => s.Cancel(Now)));
    }

    [Fact]
    public void Prazo_de_votacao_encerrado_impede_voto()
    {
        var s = BookSelection.Create("Teste", 12, 2026, 200, 300, [_u1, _u2], _u1, null, Now.AddDays(1), null, Now);
        s.ReplaceNominations(_u1, Inputs(NewBook("A"), NewBook("B"), NewBook("C")), Now);
        s.ReplaceNominations(_u2, Inputs(NewBook("D"), NewBook("E"), NewBook("F")), Now);
        s.StartVoting(Now);
        var options = s.GetVotingOptions().Where(o => !o.NominatorIds.Contains(_u1)).ToList();

        Assert.Equal("voting_deadline_passed", Code(() =>
            s.SubmitBallot(_u1, options.Select((o, i) => new BallotEntry(o.Book.Id, i + 1)).ToList(), Now.AddDays(2))));
    }

    [Fact]
    public void Cancelamento_e_permitido_em_qualquer_etapa_ativa()
    {
        var s = NewSelection();
        s.Cancel(Now);
        Assert.Equal(SelectionStatus.Cancelled, s.Status);
        Assert.Equal("nominations_closed", Code(() => s.ReplaceNominations(_u1, Inputs(NewBook("A"), NewBook("B"), NewBook("C")), Now)));
    }

    [Theory]
    [InlineData("Dom Casmurro", "dom casmurro")]
    [InlineData("  O Cortiço!! ", "o cortico")]
    [InlineData("Memórias Póstumas de Brás Cubas", "memorias postumas de bras cubas")]
    public void Normalizacao_de_titulos(string input, string expected) =>
        Assert.Equal(expected, BookNormalizer.NormalizeText(input));

    [Theory]
    [InlineData("978-85-359-0277-1", "9788535902771", true)]
    [InlineData("85-359-0277-X", "853590277X", true)]
    [InlineData("123", "123", false)]
    public void Normalizacao_de_isbn(string input, string expected, bool valid)
    {
        var normalized = BookNormalizer.NormalizeIsbn(input);
        Assert.Equal(expected, normalized);
        Assert.Equal(valid, BookNormalizer.IsValidIsbn(normalized));
    }
}
