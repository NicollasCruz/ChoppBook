using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Enums;
using ChoppBook.Tests.Infrastructure;
using Microsoft.IdentityModel.Tokens;

namespace ChoppBook.Tests.Integration;

public class AuthAndPermissionTests : ApiTestBase
{
    [Fact]
    public async Task Primeiro_usuario_e_administrador_e_demais_sao_membros()
    {
        var (admin, members) = await CreateClubAsync(1);
        Assert.Equal(UserRole.Admin, admin.Auth.User.Role);
        Assert.Equal(UserRole.Member, members[0].Auth.User.Role);
    }

    [Fact]
    public async Task Login_refresh_com_rotacao_e_logout()
    {
        var user = await RegisterAsync("Leitora");
        var client = Anonymous();

        await AssertProblem(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, "errada123"), Json),
            HttpStatusCode.BadRequest);

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, Password), Json);
        await EnsureSuccess(login);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Json))!;

        var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(auth.RefreshToken), Json);
        await EnsureSuccess(refreshed);
        var newAuth = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        Assert.NotEqual(auth.RefreshToken, newAuth.RefreshToken);

        // Refresh token já utilizado não pode ser reaproveitado.
        await AssertProblem(await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(auth.RefreshToken), Json),
            HttpStatusCode.Unauthorized);

        await EnsureSuccess(await client.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(newAuth.RefreshToken), Json));
        await AssertProblem(await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(newAuth.RefreshToken), Json),
            HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Esqueci_minha_senha_nao_revela_se_email_existe()
    {
        var client = Anonymous();
        var response = await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest("ninguem@teste.dev"), Json);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task Endpoints_protegidos_exigem_autenticacao()
    {
        var client = Anonymous();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/selections")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/statistics")).StatusCode);
    }

    [Fact]
    public async Task Token_forjado_com_perfil_admin_e_rejeitado()
    {
        var (_, members) = await CreateClubAsync(1);
        var member = members[0];

        // Token assinado com outra chave.
        var forged = CreateToken(member.Id, "Admin", "chave-falsa-com-mais-de-32-caracteres-123");
        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);

        // Token válido, mas com perfil adulterado: o perfil é sempre recarregado do banco.
        var tampered = CreateToken(member.Id, "Admin", ChoppBookFactory.JwtSecret);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tampered);
        var response = await client.PutAsJsonAsync($"/api/users/{member.Id}",
            new AdminUpdateUserRequest(UserRole.Admin, true, true), Json);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Membro_nao_pode_gerenciar_membros_nem_configuracoes()
    {
        var (admin, members) = await CreateClubAsync(1);
        var member = members[0];

        Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.PutAsJsonAsync($"/api/users/{member.Id}",
            new AdminUpdateUserRequest(UserRole.Admin, true, true), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.Client.PutAsJsonAsync("/api/settings",
            new ClubSettingsDto("Hack", 1, 2, true), Json)).StatusCode);

        // E-mails dos outros membros não são expostos a membros comuns.
        var list = await GetAsync<List<UserDto>>(member, "/api/users");
        Assert.Equal(string.Empty, list.Single(u => u.Id == admin.Id).Email);
    }

    [Fact]
    public async Task Criar_selecao_exige_permissao_concedida_pelo_admin()
    {
        var (admin, members) = await CreateClubAsync(2);
        var member = members[0];
        var request = new CreateSelectionRequest("Minha", 1, 2027, members.Select(m => m.Id).ToList(), null, null, null, null, null);

        await AssertProblem(await member.Client.PostAsJsonAsync("/api/selections", request, Json), HttpStatusCode.Forbidden);

        await EnsureSuccess(await admin.Client.PutAsJsonAsync($"/api/users/{member.Id}",
            new AdminUpdateUserRequest(UserRole.Member, true, true), Json));

        var created = await member.Client.PostAsJsonAsync("/api/selections", request, Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var selection = (await created.Content.ReadFromJsonAsync<SelectionDetailDto>(Json))!;
        Assert.True(selection.Viewer.CanManage);
        Assert.Equal(200, selection.MinPages);
        Assert.Equal(300, selection.MaxPages);
    }

    [Fact]
    public async Task Membro_desativado_perde_acesso_imediatamente()
    {
        var (admin, members) = await CreateClubAsync(1);
        var member = members[0];
        await EnsureSuccess(await admin.Client.PutAsJsonAsync($"/api/users/{member.Id}",
            new AdminUpdateUserRequest(UserRole.Member, false, false), Json));

        Assert.Equal(HttpStatusCode.Unauthorized, (await member.Client.GetAsync("/api/users/me")).StatusCode);
        await AssertProblem(await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(member.Email, Password), Json),
            HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Clube_mantem_ao_menos_um_administrador()
    {
        var (admin, _) = await CreateClubAsync(1);
        await AssertProblem(await admin.Client.PutAsJsonAsync($"/api/users/{admin.Id}",
            new AdminUpdateUserRequest(UserRole.Member, true, true), Json), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Busca_de_livros_combina_catalogo_e_fonte_externa()
    {
        var user = await RegisterAsync("Leitor");
        var results = await GetAsync<List<BookSearchResultDto>>(user, "/api/books/search?q=duna");
        Assert.Contains(results, r => r.Source == "google" && r.PageCount == 240);
    }

    private static string CreateToken(Guid userId, string role, string secret)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var token = new JwtSecurityToken("ChoppBook", "ChoppBook",
        [
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], DateTime.UtcNow, DateTime.UtcNow.AddMinutes(10), new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
