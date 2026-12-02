using ChoppBook.Api.Infrastructure;
using ChoppBook.Application.Dtos;
using ChoppBook.Application.Services;
using ChoppBook.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChoppBook.Api.Controllers;

[ApiController]
[Route("api/selections")]
[Authorize]
public sealed class SelectionsController(
    SelectionService selections,
    NominationService nominations,
    VotingService voting,
    ResultService results) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SelectionSummaryDto>> List([FromQuery] SelectionStatus? status, CancellationToken ct) =>
        selections.ListAsync(status, ct);

    [HttpGet("active")]
    public async Task<ActionResult<SelectionDetailDto>> Active(CancellationToken ct)
    {
        var active = await selections.GetActiveAsync(User.GetUserId(), ct);
        return active is null ? NoContent() : active;
    }

    [HttpGet("{id:guid}")]
    public Task<SelectionDetailDto> Get(Guid id, CancellationToken ct) => selections.GetAsync(id, User.GetUserId(), ct);

    [HttpPost]
    public async Task<ActionResult<SelectionDetailDto>> Create(CreateSelectionRequest request, CancellationToken ct)
    {
        var created = await selections.CreateAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("{id:guid}/start-voting")]
    public Task<SelectionDetailDto> StartVoting(Guid id, CancellationToken ct) =>
        selections.StartVotingAsync(id, User.GetUserId(), ct);

    [HttpPost("{id:guid}/reopen-nominations")]
    public Task<SelectionDetailDto> ReopenNominations(Guid id, [FromBody] ReopenNominationsRequest? request,
        CancellationToken ct) =>
        selections.ReopenNominationsAsync(id, User.GetUserId(), request ?? new ReopenNominationsRequest(null), ct);

    [HttpPost("{id:guid}/finish")]
    public Task<SelectionResultsDto> Finish(Guid id, CancellationToken ct) =>
        selections.FinishAsync(id, User.GetUserId(), ct);

    [HttpPost("{id:guid}/cancel")]
    public Task<SelectionDetailDto> Cancel(Guid id, CancellationToken ct) =>
        selections.CancelAsync(id, User.GetUserId(), ct);

    // ---------------------------------------------------------------- Indicações

    [HttpGet("{id:guid}/nominations")]
    public Task<IReadOnlyList<NominationOptionDto>> Nominations(Guid id, CancellationToken ct) =>
        nominations.GetAllAsync(id, User.GetUserId(), ct);

    [HttpGet("{id:guid}/nominations/me")]
    public Task<MyNominationsDto> MyNominations(Guid id, CancellationToken ct) =>
        nominations.GetMineAsync(id, User.GetUserId(), ct);

    [HttpPut("{id:guid}/nominations/me")]
    public Task<MyNominationsDto> SubmitNominations(Guid id, SubmitNominationsRequest request, CancellationToken ct) =>
        nominations.SubmitMineAsync(id, User.GetUserId(), request, ct);

    // ---------------------------------------------------------------- Votação

    [HttpGet("{id:guid}/voting-options")]
    public Task<IReadOnlyList<VotingOptionDto>> VotingOptions(Guid id, CancellationToken ct) =>
        voting.GetOptionsAsync(id, User.GetUserId(), ct);

    [HttpGet("{id:guid}/votes/me")]
    public Task<MyVoteDto> MyVote(Guid id, CancellationToken ct) => voting.GetMineAsync(id, User.GetUserId(), ct);

    [HttpPut("{id:guid}/votes/me")]
    public Task<MyVoteDto> SubmitVote(Guid id, SubmitVoteRequest request, CancellationToken ct) =>
        voting.SubmitMineAsync(id, User.GetUserId(), request, ct);

    // ---------------------------------------------------------------- Resultados

    [HttpGet("{id:guid}/results")]
    public Task<SelectionResultsDto> Results(Guid id, CancellationToken ct) => results.GetAsync(id, User.GetUserId(), ct);
}
