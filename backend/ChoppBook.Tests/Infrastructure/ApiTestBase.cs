using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChoppBook.Application.Dtos;

namespace ChoppBook.Tests.Infrastructure;

/// <summary>Base dos testes de integração: cada classe de teste recebe uma API e um banco novos.</summary>
public abstract class ApiTestBase : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected const string Password = "senhaSegura123";

    protected ChoppBookFactory Factory { get; } = new();

    public virtual async Task InitializeAsync() => await Factory.InitializeDatabaseAsync();

    public Task DisposeAsync()
    {
        Factory.Dispose();
        return Task.CompletedTask;
    }

    protected HttpClient Anonymous() => Factory.CreateClient();

    protected async Task<TestUser> RegisterAsync(string name)
    {
        var client = Factory.CreateClient();
        var email = $"{name.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@teste.dev";
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(name, email, Password), Json);
        await EnsureSuccess(response);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return new TestUser(auth.User.Id, name, email, client, auth);
    }

    /// <summary>Cria um administrador (primeiro usuário) e membros adicionais.</summary>
    protected async Task<(TestUser Admin, List<TestUser> Members)> CreateClubAsync(int members)
    {
        var admin = await RegisterAsync("Admin");
        var list = new List<TestUser>();
        for (var i = 1; i <= members; i++) list.Add(await RegisterAsync($"Membro {i}"));
        return (admin, list);
    }

    protected static async Task<SelectionDetailDto> CreateSelectionAsync(TestUser creator, IEnumerable<TestUser> participants,
        int minPages = 200, int maxPages = 300)
    {
        var request = new CreateSelectionRequest("Seleção de teste", 12, 2026, participants.Select(p => p.Id).ToList(),
            minPages, maxPages, null, null, null);
        var response = await creator.Client.PostAsJsonAsync("/api/selections", request, Json);
        await EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<SelectionDetailDto>(Json))!;
    }

    protected static NominationItemRequest Book(string title, int pages = 250, string author = "Autor Teste") =>
        new(null, title, author, pages, null, null, null, "Porque sim");

    protected static Task<HttpResponseMessage> NominateAsync(TestUser user, Guid selectionId, params NominationItemRequest[] items) =>
        user.Client.PutAsJsonAsync($"/api/selections/{selectionId}/nominations/me", new SubmitNominationsRequest(items.ToList()), Json);

    protected static async Task NominateOkAsync(TestUser user, Guid selectionId, params string[] titles)
    {
        var response = await NominateAsync(user, selectionId, titles.Select(t => Book(t)).ToArray());
        await EnsureSuccess(response);
    }

    protected static Task<HttpResponseMessage> VoteAsync(TestUser user, Guid selectionId, params (Guid BookId, int Position)[] votes) =>
        user.Client.PutAsJsonAsync($"/api/selections/{selectionId}/votes/me",
            new SubmitVoteRequest(votes.Select(v => new VoteEntryDto(v.BookId, v.Position)).ToList()), Json);

    protected static async Task<T> GetAsync<T>(TestUser user, string url)
    {
        var response = await user.Client.GetAsync(url);
        await EnsureSuccess(response);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    protected static async Task<IReadOnlyList<VotingOptionDto>> OptionsAsync(TestUser user, Guid selectionId) =>
        await GetAsync<List<VotingOptionDto>>(user, $"/api/selections/{selectionId}/voting-options");

    protected static async Task<HttpResponseMessage> PostAsync(TestUser user, string url) =>
        await user.Client.PostAsync(url, JsonContent.Create(new { }));

    protected static async Task EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new Xunit.Sdk.XunitException(
                $"Esperado sucesso, recebido {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    protected static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Esperado {(int)status}, recebido {(int)response.StatusCode}: {body}");
        if (code is not null)
        {
            using var doc = JsonDocument.Parse(body);
            Assert.Equal(code, doc.RootElement.GetProperty("code").GetString());
        }
    }
}

public sealed record TestUser(Guid Id, string Name, string Email, HttpClient Client, AuthResponse Auth);
