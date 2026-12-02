using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ChoppBook.Application.Common;
using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ChoppBook.Infrastructure.Services;

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider clock) : ITokenService
{
    public (string Token, DateTime ExpiresAt) CreateAccessToken(User user)
    {
        var o = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(o.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Name, user.Name),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Secret));
        var token = new JwtSecurityToken(o.Issuer, o.Audience, claims, now, expires,
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public string GenerateRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));

    public string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>Aleatoriedade criptograficamente segura para os sorteios de desempate.</summary>
public sealed class CryptoRandomSource : IRandomSource
{
    public int Next(int maxExclusive) => RandomNumberGenerator.GetInt32(maxExclusive);
}

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "ChoppBook <nao-responda@choppbook.local>";
    public bool EnableSsl { get; set; } = true;
}

/// <summary>
/// Envia e-mails via SMTP quando configurado; caso contrário, registra o link no log
/// (útil em desenvolvimento).
/// </summary>
public sealed class EmailSender(IOptions<SmtpOptions> options, ILogger<EmailSender> logger) : IEmailSender
{
    public async Task SendPasswordResetAsync(User user, string resetLink, CancellationToken cancellationToken)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.Host))
        {
            logger.LogInformation("SMTP não configurado. Link de redefinição de senha para {Email}: {Link}",
                user.Email, resetLink);
            return;
        }

        using var message = new MailMessage
        {
            From = new MailAddress(o.From),
            Subject = "ChoppBook — redefinição de senha",
            IsBodyHtml = true,
            Body = $"""
                    <p>Olá, {WebUtility.HtmlEncode(user.Name)}!</p>
                    <p>Recebemos um pedido para redefinir a sua senha no ChoppBook.</p>
                    <p><a href="{WebUtility.HtmlEncode(resetLink)}">Clique aqui para criar uma nova senha</a>.</p>
                    <p>Se você não fez esse pedido, ignore este e-mail.</p>
                    """
        };
        message.To.Add(new MailAddress(user.Email!, user.Name));

        using var client = new SmtpClient(o.Host, o.Port) { EnableSsl = o.EnableSsl };
        if (!string.IsNullOrWhiteSpace(o.Username))
            client.Credentials = new NetworkCredential(o.Username, o.Password);

        await client.SendMailAsync(message, cancellationToken);
    }
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Diretório físico onde os uploads são gravados (servido em /uploads).</summary>
    public string UploadsPath { get; set; } = "uploads";
}

public sealed class LocalFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private string Root => Path.GetFullPath(options.Value.UploadsPath);

    public async Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(Root, folder);
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.NewGuid():N}{extension}";

        await using var file = File.Create(Path.Combine(directory, fileName));
        await content.CopyToAsync(file, cancellationToken);
        return $"/uploads/{folder}/{fileName}";
    }

    public Task DeleteAsync(string publicUrl, CancellationToken cancellationToken)
    {
        if (!publicUrl.StartsWith("/uploads/", StringComparison.Ordinal)) return Task.CompletedTask;

        var relative = publicUrl["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(Root, relative));
        // Impede path traversal: só remove arquivos dentro da pasta de uploads.
        if (fullPath.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }
}
