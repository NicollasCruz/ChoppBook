using ChoppBook.Infrastructure.Persistence;
using ChoppBook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Tests.Integration;

public class SqliteSchemaUpdaterTests : ApiTestBase
{
    [Fact]
    public async Task Banco_local_antigo_ganha_as_tabelas_novas_sem_perder_dados()
    {
        var user = await RegisterAsync("Leitora antiga");

        // Simula um banco criado antes da funcionalidade de avaliações.
        await Factory.WithDbAsync(db => db.Database.ExecuteSqlRawAsync("DROP TABLE \"BookReviews\""));

        await Factory.WithDbAsync(async db =>
        {
            await SqliteSchemaUpdater.EnsureSchemaAsync(db);
            await SqliteSchemaUpdater.EnsureSchemaAsync(db); // idempotente

            Assert.Equal(0, await db.BookReviews.CountAsync());
            Assert.True(await db.Users.AnyAsync(u => u.Id == user.Id));
        });

        // O índice único também foi recriado.
        await Factory.WithDbAsync(async db =>
        {
            var indexes = await db.Database
                .SqlQueryRaw<string>("SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'index' AND tbl_name = 'BookReviews'")
                .ToListAsync();
            Assert.Contains("IX_BookReviews_BookId_UserId", indexes);
        });
    }
}
