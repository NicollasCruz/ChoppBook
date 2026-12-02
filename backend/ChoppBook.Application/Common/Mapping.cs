using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;

namespace ChoppBook.Application.Common;

public static class Mapping
{
    public static BookDto ToDto(this Book b) =>
        new(b.Id, b.Title, b.Author, b.ISBN, b.PageCount, b.CoverImageUrl, b.Synopsis);

    public static UserSummaryDto ToSummary(this User u) => new(u.Id, u.Name, u.ProfileImageUrl);

    public static UserDto ToDto(this User u, ClubSettings settings) =>
        new(u.Id, u.Name, u.Email ?? string.Empty, u.ProfileImageUrl, u.Role, u.IsActive, u.CanCreateSelections,
            Permissions.MayCreateSelections(u, settings), u.CreatedAt);

    public static SelectionProgressDto ToProgress(this BookSelection s) =>
        new(s.Participants.Count, s.Participants.Count(p => p.HasNominated), s.Participants.Count(p => p.HasVoted));

    public static SelectionSummaryDto ToSummary(this BookSelection s) =>
        new(s.Id, s.Title, s.ReferenceMonth, s.ReferenceYear, s.Status, s.CreatedBy.ToSummary(), s.CreatedAt,
            s.FinishedAt, s.ToProgress(), s.WinnerBook?.ToDto());
}

public static class Permissions
{
    public static bool MayCreateSelections(User user, ClubSettings settings) =>
        user.IsActive && (user.IsAdmin || user.CanCreateSelections || settings.MembersCanCreateSelections);

    /// <summary>O criador conduz as etapas; administradores também podem conduzir (ex.: criador ausente).</summary>
    public static bool CanManageSelection(User user, BookSelection selection) =>
        user.IsActive && (user.IsAdmin || selection.CreatedByUserId == user.Id);
}
