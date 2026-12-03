using ChoppBook.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ChoppBook.Application.Common;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Book> Books { get; }
    DbSet<BookSelection> BookSelections { get; }
    DbSet<SelectionParticipant> SelectionParticipants { get; }
    DbSet<BookNomination> BookNominations { get; }
    DbSet<Vote> Votes { get; }
    DbSet<SelectionResult> SelectionResults { get; }
    DbSet<BookReview> BookReviews { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<ClubSettings> ClubSettings { get; }

    DatabaseFacade Database { get; }
    ChangeTracker ChangeTracker { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Notifica clientes conectados (SignalR) sobre mudanças em uma seleção.</summary>
public interface ISelectionNotifier
{
    Task SelectionChangedAsync(Guid selectionId, CancellationToken cancellationToken = default);
}

public sealed record ExternalBook(
    string Source,
    string? ExternalId,
    string Title,
    string Author,
    string? Isbn,
    int? PageCount,
    string? CoverImageUrl,
    string? Synopsis);

/// <summary>Busca em catálogos externos (Google Books / Open Library).</summary>
public interface IBookCatalogClient
{
    Task<IReadOnlyList<ExternalBook>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken);
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string token);
}

public interface IEmailSender
{
    Task SendPasswordResetAsync(User user, string resetLink, CancellationToken cancellationToken);
}

public interface IFileStorage
{
    /// <summary>Salva o arquivo e retorna a URL pública relativa.</summary>
    Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken);
    Task DeleteAsync(string publicUrl, CancellationToken cancellationToken);
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ChoppBook";
    public string Audience { get; set; } = "ChoppBook";
    public string Secret { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}

public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>URL do frontend, usada no link de redefinição de senha.</summary>
    public string FrontendUrl { get; set; } = "http://localhost:4200";
}
