using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Services;

public class UserService(IAppDbContext db, ClubSettingsService settingsService, IFileStorage fileStorage)
{
    private const long MaxAvatarBytes = 2 * 1024 * 1024;

    public async Task<User> GetActiveUserAsync(Guid userId, CancellationToken ct) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
        ?? throw new ForbiddenException("Usuário inativo ou inexistente.");

    public async Task<UserDto> GetMeAsync(Guid userId, CancellationToken ct)
    {
        var user = await GetActiveUserAsync(userId, ct);
        return user.ToDto(await settingsService.GetEntityAsync(ct));
    }

    /// <summary>Administradores veem todos os membros; demais usuários veem apenas os ativos.</summary>
    public async Task<IReadOnlyList<UserDto>> ListAsync(Guid requesterId, CancellationToken ct)
    {
        var requester = await GetActiveUserAsync(requesterId, ct);
        var settings = await settingsService.GetEntityAsync(ct);

        var query = db.Users.AsNoTracking();
        if (!requester.IsAdmin) query = query.Where(u => u.IsActive);

        var users = await query.OrderBy(u => u.Name).ToListAsync(ct);
        return users.Select(u =>
        {
            var dto = u.ToDto(settings);
            // E-mails dos demais membros são visíveis apenas para administradores.
            return requester.IsAdmin || u.Id == requesterId ? dto : dto with { Email = string.Empty };
        }).ToList();
    }

    public async Task<UserDto> UpdateMeAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await GetActiveUserAsync(userId, ct);
        user.Name = request.Name.Trim();
        if (request.ProfileImageUrl is not null)
        {
            var url = request.ProfileImageUrl.Trim();
            if (url.Length > 0 && !IsAllowedImageUrl(url))
                throw new ValidationException("Informe uma URL de imagem válida (http ou https).");
            user.ProfileImageUrl = url.Length == 0 ? null : url;
        }
        await db.SaveChangesAsync(ct);
        return user.ToDto(await settingsService.GetEntityAsync(ct));
    }

    public async Task<UserDto> UploadAvatarAsync(Guid userId, Stream content, long length, string contentType,
        CancellationToken ct)
    {
        if (length <= 0 || length > MaxAvatarBytes)
            throw new ValidationException("A foto deve ter no máximo 2 MB.");

        var extension = contentType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => throw new ValidationException("Formato de imagem não suportado. Use JPG, PNG ou WEBP.")
        };

        await using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (!HasValidImageSignature(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), extension))
            throw new ValidationException("O arquivo enviado não é uma imagem válida.");
        buffer.Position = 0;

        var user = await GetActiveUserAsync(userId, ct);
        var previous = user.ProfileImageUrl;
        user.ProfileImageUrl = await fileStorage.SaveAsync(buffer, "avatars", extension, ct);
        await db.SaveChangesAsync(ct);

        if (previous is not null) await fileStorage.DeleteAsync(previous, ct);
        return user.ToDto(await settingsService.GetEntityAsync(ct));
    }

    public async Task<UserDto> AdminUpdateAsync(Guid adminId, Guid userId, AdminUpdateUserRequest request,
        CancellationToken ct)
    {
        var admin = await GetActiveUserAsync(adminId, ct);
        if (!admin.IsAdmin) throw new ForbiddenException();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("Membro não encontrado.");

        if (!Enum.IsDefined(request.Role))
            throw new ValidationException("Perfil de acesso inválido.");

        var losesAdmin = user.IsAdmin && (request.Role != UserRole.Admin || !request.IsActive);
        if (losesAdmin)
        {
            var otherActiveAdmins = await db.Users.CountAsync(
                u => u.Id != user.Id && u.Role == UserRole.Admin && u.IsActive, ct);
            if (otherActiveAdmins == 0)
                throw new ValidationException("O clube precisa de pelo menos um administrador ativo.");
        }

        user.Role = request.Role;
        user.IsActive = request.IsActive;
        user.CanCreateSelections = request.CanCreateSelections;

        if (!user.IsActive)
        {
            // Encerra as sessões do membro desativado.
            var tokens = await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAt == null).ToListAsync(ct);
            foreach (var t in tokens) t.RevokedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return user.ToDto(await settingsService.GetEntityAsync(ct));
    }

    public static bool IsAllowedImageUrl(string url) =>
        url.StartsWith("/uploads/", StringComparison.Ordinal) ||
        (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));

    private static bool HasValidImageSignature(ReadOnlySpan<byte> data, string extension) => extension switch
    {
        ".jpg" => data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF,
        ".png" => data.Length > 8 && data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        ".webp" => data.Length > 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8),
        _ => false
    };
}

public class ClubSettingsService(IAppDbContext db, TimeProvider clock)
{
    public async Task<ClubSettings> GetEntityAsync(CancellationToken ct)
    {
        var settings = await db.ClubSettings.FirstOrDefaultAsync(s => s.Id == ClubSettings.SingletonId, ct);
        if (settings is not null) return settings;

        settings = new ClubSettings { UpdatedAt = clock.GetUtcNow().UtcDateTime, SelectionLock = Guid.NewGuid() };
        db.ClubSettings.Add(settings);
        await db.SaveChangesAsync(ct);
        return settings;
    }

    public async Task<ClubSettingsDto> GetAsync(CancellationToken ct)
    {
        var s = await GetEntityAsync(ct);
        return new ClubSettingsDto(s.ClubName, s.DefaultMinPages, s.DefaultMaxPages, s.MembersCanCreateSelections);
    }

    public async Task<ClubSettingsDto> UpdateAsync(ClubSettingsDto request, CancellationToken ct)
    {
        if (request.DefaultMaxPages < request.DefaultMinPages)
            throw new ValidationException("O limite máximo de páginas deve ser maior ou igual ao mínimo.");

        var s = await GetEntityAsync(ct);
        s.ClubName = request.ClubName.Trim();
        s.DefaultMinPages = request.DefaultMinPages;
        s.DefaultMaxPages = request.DefaultMaxPages;
        s.MembersCanCreateSelections = request.MembersCanCreateSelections;
        s.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }
}
