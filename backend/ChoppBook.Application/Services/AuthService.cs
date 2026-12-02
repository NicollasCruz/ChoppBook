using ChoppBook.Application.Common;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ChoppBook.Application.Services;

public class AuthService(
    UserManager<User> userManager,
    IAppDbContext db,
    ITokenService tokenService,
    IEmailSender emailSender,
    ClubSettingsService settingsService,
    IOptions<JwtOptions> jwtOptions,
    IOptions<AppOptions> appOptions,
    TimeProvider clock)
{
    private const string InvalidCredentials = "E-mail ou senha inválidos.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
            throw new ConflictException("Já existe uma conta cadastrada com este e-mail.");

        // O primeiro usuário do clube torna-se administrador.
        var isFirstUser = !await db.Users.AnyAsync(ct);

        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            Name = request.Name.Trim(),
            Role = isFirstUser ? UserRole.Admin : UserRole.Member,
            IsActive = true,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded) throw IdentityErrors(result);

        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null) throw new ValidationException(InvalidCredentials);

        if (await userManager.IsLockedOutAsync(user))
            throw new ValidationException("Conta temporariamente bloqueada por excesso de tentativas. Tente novamente mais tarde.");

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            throw new ValidationException(InvalidCredentials);
        }

        if (!user.IsActive)
            throw new ForbiddenException("Sua conta está desativada. Fale com um administrador do clube.");

        await userManager.ResetAccessFailedCountAsync(user);
        return await IssueTokensAsync(user, ct);
    }

    /// <summary>Troca um refresh token válido por um novo par de tokens (rotação).</summary>
    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = tokenService.HashToken(request.RefreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null || !stored.IsActive(now) || !stored.User.IsActive)
            throw new UnauthorizedException("Sessão expirada. Faça login novamente.");

        stored.RevokedAt = now;
        return await IssueTokensAsync(stored.User, ct);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = tokenService.HashToken(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Sempre conclui sem erro, para não revelar quais e-mails estão cadastrados.</summary>
    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive) return;

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = $"{appOptions.Value.FrontendUrl.TrimEnd('/')}/reset-password" +
                   $"?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        await emailSender.SendPasswordResetAsync(user, link, ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null) throw new ValidationException("Link de redefinição inválido ou expirado.");

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "InvalidToken"))
                throw new ValidationException("Link de redefinição inválido ou expirado.");
            throw IdentityErrors(result);
        }

        await RevokeAllRefreshTokensAsync(user.Id, ct);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("Usuário não encontrado.");
        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "PasswordMismatch"))
                throw new ValidationException("A senha atual está incorreta.");
            throw IdentityErrors(result);
        }
    }

    public async Task RevokeAllRefreshTokensAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var tokens = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in tokens) t.RevokedAt = now;
        await db.SaveChangesAsync(ct);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var (accessToken, expiresAt) = tokenService.CreateAccessToken(user);
        var refreshToken = tokenService.GenerateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenService.HashToken(refreshToken),
            CreatedAt = now,
            ExpiresAt = now.AddDays(jwtOptions.Value.RefreshTokenDays)
        });
        await db.SaveChangesAsync(ct);

        var settings = await settingsService.GetEntityAsync(ct);
        return new AuthResponse(accessToken, expiresAt, refreshToken, user.ToDto(settings));
    }

    private static ValidationException IdentityErrors(IdentityResult result)
    {
        var messages = result.Errors.Select(e => TranslateIdentityError(e)).Distinct().ToArray();
        return new ValidationException(string.Join(" ", messages),
            new Dictionary<string, string[]> { ["password"] = messages });
    }

    private static string TranslateIdentityError(IdentityError error) => error.Code switch
    {
        "PasswordTooShort" => "A senha deve ter pelo menos 8 caracteres.",
        "PasswordRequiresDigit" => "A senha deve conter pelo menos um número.",
        "PasswordRequiresLower" => "A senha deve conter pelo menos uma letra minúscula.",
        "PasswordRequiresUpper" => "A senha deve conter pelo menos uma letra maiúscula.",
        "PasswordRequiresNonAlphanumeric" => "A senha deve conter pelo menos um caractere especial.",
        "DuplicateUserName" or "DuplicateEmail" => "Já existe uma conta cadastrada com este e-mail.",
        "InvalidEmail" => "E-mail inválido.",
        _ => error.Description
    };
}
