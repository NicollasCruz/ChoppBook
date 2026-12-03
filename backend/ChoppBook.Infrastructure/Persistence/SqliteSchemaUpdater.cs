using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Infrastructure.Persistence;

/// <summary>
/// SQLite (desenvolvimento/testes) não usa migrações: <c>EnsureCreated</c> só age em banco vazio. Para um banco
/// local já existente, cria as tabelas e índices novos do modelo (ex.: após um pull) sem apagar dados.
/// Colunas novas em tabelas existentes não são tratadas; nesse caso, apague o arquivo do banco local.
/// </summary>
public static class SqliteSchemaUpdater
{
    public static async Task EnsureSchemaAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Database.EnsureCreatedAsync(ct)) return;

        var script = db.Database.GenerateCreateScript()
            .Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS ")
            .Replace("CREATE UNIQUE INDEX ", "CREATE UNIQUE INDEX IF NOT EXISTS ")
            .Replace("CREATE INDEX ", "CREATE INDEX IF NOT EXISTS ")
            .Replace("\r\n", "\n");

        foreach (var statement in script.Split(";\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (statement.StartsWith("CREATE", StringComparison.Ordinal))
                await db.Database.ExecuteSqlRawAsync(statement, ct);
        }
    }
}
