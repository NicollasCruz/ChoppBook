using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ChoppBook.Application.Common;

namespace ChoppBook.Api.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new UnauthorizedException("Sessão inválida. Faça login novamente.");
}
