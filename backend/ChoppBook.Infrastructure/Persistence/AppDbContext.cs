using ChoppBook.Application.Common;
using ChoppBook.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ChoppBook.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookSelection> BookSelections => Set<BookSelection>();
    public DbSet<SelectionParticipant> SelectionParticipants => Set<SelectionParticipant>();
    public DbSet<BookNomination> BookNominations => Set<BookNomination>();
    public DbSet<Vote> Votes => Set<Vote>();
    public DbSet<SelectionResult> SelectionResults => Set<SelectionResult>();
    public DbSet<BookReview> BookReviews => Set<BookReview>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<ClubSettings> ClubSettings => Set<ClubSettings>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Todas as datas são armazenadas e lidas como UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Os Ids das entidades do domínio são gerados pela aplicação (Guid.NewGuid). Sem isto o EF
        // trataria filhos novos adicionados a coleções como registros existentes (UPDATE em vez de INSERT).
        Type[] domainEntities =
        [
            typeof(Book), typeof(BookSelection), typeof(SelectionParticipant), typeof(BookNomination),
            typeof(Vote), typeof(SelectionResult), typeof(BookReview), typeof(RefreshToken)
        ];
        foreach (var type in domainEntities)
            builder.Entity(type).Property(nameof(Book.Id)).ValueGeneratedNever();
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
