using ChoppBook.Application.Common;
using ChoppBook.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ChoppBook.Tests.Infrastructure;

/// <summary>
/// Sobe a API real em memória usando um banco SQLite em arquivo temporário (um por instância),
/// o que permite múltiplas conexões simultâneas nos testes de concorrência.
/// </summary>
public sealed class ChoppBookFactory : WebApplicationFactory<Program>
{
    public const string JwtSecret = "chave-de-teste-com-pelo-menos-32-caracteres!!";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"choppbook-tests-{Guid.NewGuid():N}.db");
    private readonly string _uploadsPath = Path.Combine(Path.GetTempPath(), $"choppbook-uploads-{Guid.NewGuid():N}");

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = _databasePath,
        DefaultTimeout = 30,
        Pooling = false
    }.ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", "Host=nao-utilizado");
        builder.UseSetting("Jwt:Secret", JwtSecret);
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Seed:Enabled", "false");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "100000");
        builder.UseSetting("Storage:UploadsPath", _uploadsPath);
        builder.UseSetting("OpenApi:Enabled", "false");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(ConnectionString));

            services.RemoveAll<IBookCatalogClient>();
            services.AddSingleton<IBookCatalogClient, FakeBookCatalogClient>();
        });
    }

    public async Task InitializeDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        TryDelete(() => File.Delete(_databasePath));
        TryDelete(() => Directory.Delete(_uploadsPath, true));
    }

    private static void TryDelete(Action action)
    {
        try { action(); } catch { /* arquivo temporário: ignorar */ }
    }
}

public sealed class FakeBookCatalogClient : IBookCatalogClient
{
    public Task<IReadOnlyList<ExternalBook>> SearchAsync(string query, int maxResults, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ExternalBook>>(
        [
            new ExternalBook("google", "abc123", "Livro Externo de " + query, "Autora Externa", "9780000000002", 240,
                "https://example.com/capa.jpg", "Sinopse externa.")
        ]);
}
