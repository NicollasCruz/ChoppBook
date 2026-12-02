using Microsoft.EntityFrameworkCore;

namespace ChoppBook.Application.Common;

/// <summary>
/// Reexecuta uma operação de escrita quando outra requisição alterou os mesmos dados
/// (token de concorrência da seleção ou violação de índice único). A operação deve
/// recarregar tudo o que precisa a cada tentativa.
/// </summary>
public static class ConcurrencyRetry
{
    public static async Task<T> ExecuteAsync<T>(IAppDbContext db, Func<Task<T>> operation, int maxAttempts = 4)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (DbUpdateException) when (attempt < maxAttempts)
            {
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                throw new ConflictException("Outra alteração foi registrada ao mesmo tempo. Tente novamente.");
            }
        }
    }

    public static Task ExecuteAsync(IAppDbContext db, Func<Task> operation, int maxAttempts = 4) =>
        ExecuteAsync(db, async () =>
        {
            await operation();
            return true;
        }, maxAttempts);
}
