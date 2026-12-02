using ChoppBook.Api.Infrastructure;
using ChoppBook.Application.Dtos;
using ChoppBook.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChoppBook.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController(UserService users, AuthService auth) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<UserDto>> List(CancellationToken ct) => users.ListAsync(User.GetUserId(), ct);

    [HttpGet("me")]
    public Task<UserDto> Me(CancellationToken ct) => users.GetMeAsync(User.GetUserId(), ct);

    [HttpPut("me")]
    public Task<UserDto> UpdateMe(UpdateProfileRequest request, CancellationToken ct) =>
        users.UpdateMeAsync(User.GetUserId(), request, ct);

    [HttpPost("me/avatar")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<UserDto> UploadAvatar(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await users.UploadAvatarAsync(User.GetUserId(), stream, file.Length, file.ContentType, ct);
    }

    [HttpPut("me/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(User.GetUserId(), request, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public Task<UserDto> AdminUpdate(Guid id, AdminUpdateUserRequest request, CancellationToken ct) =>
        users.AdminUpdateAsync(User.GetUserId(), id, request, ct);
}

[ApiController]
[Route("api/settings")]
[Authorize]
public sealed class SettingsController(ClubSettingsService settings) : ControllerBase
{
    [HttpGet]
    public Task<ClubSettingsDto> Get(CancellationToken ct) => settings.GetAsync(ct);

    [HttpPut]
    [Authorize(Roles = "Admin")]
    public Task<ClubSettingsDto> Update(ClubSettingsDto request, CancellationToken ct) => settings.UpdateAsync(request, ct);
}

[ApiController]
[Route("api/books")]
[Authorize]
public sealed class BooksController(BookService books) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BookDto>> List([FromQuery] string? query, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default) => books.ListAsync(query, page, pageSize, ct);

    [HttpGet("search")]
    public Task<IReadOnlyList<BookSearchResultDto>> Search([FromQuery] string q, CancellationToken ct) =>
        books.SearchAsync(q ?? string.Empty, ct);

    [HttpGet("{id:guid}")]
    public Task<BookDto> Get(Guid id, CancellationToken ct) => books.GetAsync(id, ct);
}

[ApiController]
[Route("api")]
[Authorize]
public sealed class OverviewController(ClubOverviewService overview) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard(CancellationToken ct) => overview.GetDashboardAsync(User.GetUserId(), ct);

    [HttpGet("bookshelf")]
    public Task<IReadOnlyList<BookshelfEntryDto>> Bookshelf([FromQuery] int? year, [FromQuery] string? author,
        [FromQuery] string? title, CancellationToken ct) => overview.GetBookshelfAsync(year, author, title, ct);

    [HttpGet("statistics")]
    public Task<StatisticsDto> Statistics(CancellationToken ct) => overview.GetStatisticsAsync(ct);
}
