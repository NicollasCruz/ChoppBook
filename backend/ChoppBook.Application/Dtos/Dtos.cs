using System.ComponentModel.DataAnnotations;
using ChoppBook.Domain.Enums;

namespace ChoppBook.Application.Dtos;

// ---------------------------------------------------------------- Autenticação

public sealed record RegisterRequest(
    [Required, StringLength(80, MinimumLength = 2)] string Name,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record ForgotPasswordRequest([Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [Required, EmailAddress] string Email,
    [Required] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, UserDto User);

// ---------------------------------------------------------------- Usuários e clube

public sealed record UserDto(
    Guid Id,
    string Name,
    string Email,
    string? ProfileImageUrl,
    UserRole Role,
    bool IsActive,
    bool CanCreateSelections,
    bool MayCreateSelections,
    DateTime CreatedAt);

public sealed record UserSummaryDto(Guid Id, string Name, string? ProfileImageUrl);

public sealed record UpdateProfileRequest(
    [Required, StringLength(80, MinimumLength = 2)] string Name,
    [StringLength(500)] string? ProfileImageUrl);

public sealed record AdminUpdateUserRequest(UserRole Role, bool IsActive, bool CanCreateSelections);

public sealed record ClubSettingsDto(
    [Required, StringLength(80, MinimumLength = 2)] string ClubName,
    [Range(1, 10000)] int DefaultMinPages,
    [Range(1, 10000)] int DefaultMaxPages,
    bool MembersCanCreateSelections);

// ---------------------------------------------------------------- Livros

public sealed record BookDto(
    Guid Id,
    string Title,
    string Author,
    string? Isbn,
    int PageCount,
    string? CoverImageUrl,
    string? Synopsis);

public sealed record BookSearchResultDto(
    string Source,
    Guid? BookId,
    string? ExternalId,
    string Title,
    string Author,
    string? Isbn,
    int? PageCount,
    string? CoverImageUrl,
    string? Synopsis);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

// ---------------------------------------------------------------- Seleções

public sealed record CreateSelectionRequest(
    [Required, StringLength(120, MinimumLength = 2)] string Title,
    [Range(1, 12)] int ReferenceMonth,
    [Range(2000, 2100)] int ReferenceYear,
    [Required] List<Guid> ParticipantIds,
    [Range(1, 10000)] int? MinPages,
    [Range(1, 10000)] int? MaxPages,
    DateTime? NominationDeadline,
    DateTime? VotingDeadline,
    [StringLength(2000)] string? Notes);

public sealed record ReopenNominationsRequest(DateTime? NominationDeadline);

public sealed record SelectionProgressDto(int Participants, int Nominated, int Voted);

public sealed record SelectionSummaryDto(
    Guid Id,
    string Title,
    int ReferenceMonth,
    int ReferenceYear,
    SelectionStatus Status,
    UserSummaryDto CreatedBy,
    DateTime CreatedAt,
    DateTime? FinishedAt,
    SelectionProgressDto Progress,
    BookDto? WinnerBook);

public sealed record ParticipantStatusDto(
    Guid UserId,
    string Name,
    string? ProfileImageUrl,
    bool HasNominated,
    bool HasVoted);

public sealed record SelectionDetailDto(
    Guid Id,
    string Title,
    int ReferenceMonth,
    int ReferenceYear,
    SelectionStatus Status,
    int MinPages,
    int MaxPages,
    string? Notes,
    UserSummaryDto CreatedBy,
    DateTime CreatedAt,
    DateTime? NominationDeadline,
    DateTime? VotingDeadline,
    DateTime? VotingStartedAt,
    DateTime? FinishedAt,
    DateTime? CancelledAt,
    BookDto? WinnerBook,
    SelectionProgressDto Progress,
    IReadOnlyList<ParticipantStatusDto> Participants,
    SelectionViewerDto Viewer);

/// <summary>Informações e ações disponíveis para o usuário que consulta a seleção.</summary>
public sealed record SelectionViewerDto(
    bool IsParticipant,
    bool HasNominated,
    bool HasVoted,
    bool CanManage,
    IReadOnlyList<string> AvailableActions,
    IReadOnlyList<string> ParticipantsWithoutEnoughOptions);

// ---------------------------------------------------------------- Indicações

public sealed record NominationItemRequest(
    Guid? BookId,
    [StringLength(300)] string? Title,
    [StringLength(200)] string? Author,
    [Range(1, 10000)] int? PageCount,
    [StringLength(20)] string? Isbn,
    [StringLength(1000)] string? CoverImageUrl,
    [StringLength(4000)] string? Synopsis,
    [StringLength(1000)] string? Justification);

public sealed record SubmitNominationsRequest([Required] List<NominationItemRequest> Items);

public sealed record MyNominationDto(BookDto Book, string? Justification);

public sealed record MyNominationsDto(
    IReadOnlyList<MyNominationDto> Items,
    DateTime? SubmittedAt,
    int MinPages,
    int MaxPages,
    bool CanEdit);

public sealed record NominationOptionDto(
    BookDto Book,
    IReadOnlyList<string> Justifications,
    int NominationCount,
    bool NominatedByMe,
    IReadOnlyList<UserSummaryDto>? Nominators);

// ---------------------------------------------------------------- Votação

public sealed record VotingOptionDto(BookDto Book, IReadOnlyList<string> Justifications, bool IsEligible);

public sealed record VoteEntryDto(Guid BookId, int Position);

public sealed record SubmitVoteRequest([Required] List<VoteEntryDto> Votes);

public sealed record MyVoteDto(IReadOnlyList<VoteEntryDto> Votes, DateTime? SubmittedAt, bool CanEdit);

// ---------------------------------------------------------------- Resultados

public sealed record RankingEntryDto(
    int Position,
    BookDto Book,
    int FirstPlaceVotes,
    int SecondPlaceVotes,
    int ThirdPlaceVotes,
    int TotalPoints,
    double PointsPercentage,
    bool IsWinner,
    bool DecidedByDraw,
    IReadOnlyList<UserSummaryDto> Nominators);

public sealed record SelectionResultsDto(
    Guid SelectionId,
    string Title,
    int ReferenceMonth,
    int ReferenceYear,
    DateTime FinishedAt,
    int BallotsCount,
    int TotalPoints,
    bool TieBrokenByDraw,
    RankingEntryDto Winner,
    IReadOnlyList<RankingEntryDto> Ranking);

// ---------------------------------------------------------------- Estante, dashboard e estatísticas

public sealed record BookshelfEntryDto(
    Guid SelectionId,
    string SelectionTitle,
    int ReferenceMonth,
    int ReferenceYear,
    BookDto Book,
    int TotalPoints,
    IReadOnlyList<UserSummaryDto> Nominators,
    DateTime FinishedAt,
    double? AverageRating,
    int ReviewCount);

public sealed record PendingActionDto(string Type, string Message, Guid SelectionId, string Route);

public sealed record DashboardDto(
    string UserName,
    BookshelfEntryDto? CurrentBook,
    SelectionDetailDto? ActiveSelection,
    IReadOnlyList<PendingActionDto> PendingActions,
    IReadOnlyList<BookshelfEntryDto> RecentReads,
    bool CanCreateSelection);

public sealed record NamedCountDto(Guid? Id, string Name, int Count);

public sealed record MemberParticipationDto(
    Guid UserId,
    string Name,
    string? ProfileImageUrl,
    int Selections,
    int Nominated,
    int Voted,
    double ParticipationRate);

public sealed record StatisticsDto(
    int TotalSelectedBooks,
    int TotalPages,
    double AveragePages,
    int TotalNominations,
    int TotalVotes,
    int FinishedSelections,
    IReadOnlyList<NamedCountDto> TopWinningNominators,
    IReadOnlyList<NamedCountDto> TopAuthors,
    IReadOnlyList<MemberParticipationDto> Participation,
    IReadOnlyList<BookshelfEntryDto> PagesByBook);

// ---------------------------------------------------------------- Avaliações e ranking dos livros lidos

public sealed record SubmitReviewRequest(
    [Range(1, 5)] int Rating,
    [StringLength(2000)] string? Comment);

/// <summary>Nota geral: média das avaliações (1 casa decimal) e distribuição de 1 a 5 estrelas.</summary>
public sealed record RatingSummaryDto(double? Average, int Count, IReadOnlyList<int> Distribution);

public sealed record BookReviewDto(
    Guid Id,
    UserSummaryDto User,
    int Rating,
    string? Comment,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool CanDelete);

/// <summary>Seleção em que o livro foi o vencedor (lido pelo clube).</summary>
public sealed record BookReadingDto(Guid SelectionId, string SelectionTitle, int ReferenceMonth, int ReferenceYear);

public sealed record BookReviewsDto(
    BookDto Book,
    IReadOnlyList<BookReadingDto> Readings,
    RatingSummaryDto Summary,
    int? RankingPosition,
    int RankedBooks,
    bool CanReview,
    BookReviewDto? MyReview,
    IReadOnlyList<BookReviewDto> Reviews);

public sealed record BookRankingEntryDto(
    int? Position,
    BookDto Book,
    double? AverageRating,
    int ReviewCount,
    int? MyRating,
    int LastReadMonth,
    int LastReadYear);
