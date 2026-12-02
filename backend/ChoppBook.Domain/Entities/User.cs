using ChoppBook.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace ChoppBook.Domain.Entities;

/// <summary>Membro do clube. Estende o usuário do ASP.NET Core Identity.</summary>
public class User : IdentityUser<Guid>
{
    public string Name { get; set; } = string.Empty;
    public string? ProfileImageUrl { get; set; }
    public UserRole Role { get; set; } = UserRole.Member;
    public bool IsActive { get; set; } = true;

    /// <summary>Permissão concedida pelo administrador para criar seleções.</summary>
    public bool CanCreateSelections { get; set; }

    public DateTime CreatedAt { get; set; }

    public bool IsAdmin => Role == UserRole.Admin;
}

public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>Hash SHA-256 do token. O valor em texto puro nunca é persistido.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;
}

/// <summary>Configurações do clube (registro único, Id = 1).</summary>
public class ClubSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string ClubName { get; set; } = "ChoppBook";
    public int DefaultMinPages { get; set; } = 200;
    public int DefaultMaxPages { get; set; } = 300;

    /// <summary>Quando verdadeiro, qualquer membro ativo pode criar seleções.</summary>
    public bool MembersCanCreateSelections { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Token de concorrência renovado a cada criação de seleção. Garante que duas seleções
    /// ativas não sejam criadas simultaneamente.
    /// </summary>
    public Guid SelectionLock { get; set; }
}
