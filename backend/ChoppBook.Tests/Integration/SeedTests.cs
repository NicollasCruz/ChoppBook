using System.Net.Http.Headers;
using System.Net.Http.Json;
using ChoppBook.Application.Dtos;
using ChoppBook.Domain.Enums;
using ChoppBook.Infrastructure.Persistence;
using ChoppBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChoppBook.Tests.Integration;

public class SeedTests : ApiTestBase
{
    [Fact]
    public async Task Dados_de_demonstracao_sao_validos_e_utilizaveis()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(Password);
            // Idempotente: uma segunda execução não duplica dados.
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync(Password);
        }

        await Factory.WithDbAsync(async db =>
        {
            Assert.Equal(6, await db.Users.CountAsync());
            Assert.Equal(3, await db.BookSelections.CountAsync(s => s.Status == SelectionStatus.Finished));
            Assert.Equal(1, await db.BookSelections.CountAsync(s => s.Status == SelectionStatus.AwaitingNominations));
            // Cada mês de demonstração tem um vencedor diferente.
            var winners = await db.BookSelections.Where(s => s.WinnerBookId != null).Select(s => s.WinnerBookId).ToListAsync();
            Assert.Equal(3, winners.Distinct().Count());
        });

        var client = Anonymous();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ana@choppbook.dev", Password), Json);
        await EnsureSuccess(login);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var dashboard = (await client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json))!;
        Assert.NotNull(dashboard.ActiveSelection);
        Assert.Equal(3, dashboard.RecentReads.Count);
        Assert.Contains(dashboard.PendingActions, p => p.Type == "nominate");

        var stats = (await client.GetFromJsonAsync<StatisticsDto>("/api/statistics", Json))!;
        Assert.Equal(3, stats.TotalSelectedBooks);
        Assert.Equal(6, stats.Participation.Count);

        // Todos os livros lidos têm avaliações e posições distintas no ranking.
        var ranking = (await client.GetFromJsonAsync<List<BookRankingEntryDto>>("/api/books/ranking", Json))!;
        Assert.Equal(3, ranking.Count);
        Assert.Equal([1, 2, 3], ranking.Select(r => r.Position));
        Assert.All(dashboard.RecentReads, r => Assert.True(r.ReviewCount > 0));

        var finished = dashboard.RecentReads[0].SelectionId;
        var results = (await client.GetFromJsonAsync<SelectionResultsDto>($"/api/selections/{finished}/results", Json))!;
        Assert.Equal(results.BallotsCount * 6, results.TotalPoints);
    }
}
