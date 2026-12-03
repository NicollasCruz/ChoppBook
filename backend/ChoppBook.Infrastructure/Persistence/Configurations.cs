using ChoppBook.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChoppBook.Infrastructure.Persistence;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.Property(u => u.Name).HasMaxLength(80).IsRequired();
        b.Property(u => u.ProfileImageUrl).HasMaxLength(500);
        b.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        b.Property(u => u.IsActive).HasDefaultValue(true);
        b.Ignore(u => u.IsAdmin);
        b.HasIndex(u => u.Email);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.HasKey(t => t.Id);
        b.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ClubSettingsConfiguration : IEntityTypeConfiguration<ClubSettings>
{
    public void Configure(EntityTypeBuilder<ClubSettings> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.ClubName).HasMaxLength(80).IsRequired();
        b.Property(s => s.SelectionLock).IsConcurrencyToken();
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ClubSettings_Singleton", "\"Id\" = 1");
            t.HasCheckConstraint("CK_ClubSettings_Pages", "\"DefaultMinPages\" > 0 AND \"DefaultMaxPages\" >= \"DefaultMinPages\"");
        });
    }
}

internal sealed class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.Property(x => x.Author).HasMaxLength(200).IsRequired();
        b.Property(x => x.ISBN).HasMaxLength(13);
        b.Property(x => x.CoverImageUrl).HasMaxLength(1000);
        b.Property(x => x.Synopsis).HasMaxLength(4000);
        b.Property(x => x.NormalizedTitle).HasMaxLength(300).IsRequired();
        b.Property(x => x.NormalizedAuthor).HasMaxLength(200).IsRequired();

        // Chaves de consolidação: o mesmo livro nunca é cadastrado duas vezes.
        b.HasIndex(x => new { x.NormalizedTitle, x.NormalizedAuthor }).IsUnique();
        b.HasIndex(x => x.ISBN).IsUnique();

        b.ToTable(t => t.HasCheckConstraint("CK_Books_PageCount", "\"PageCount\" > 0"));
    }
}

internal sealed class BookSelectionConfiguration : IEntityTypeConfiguration<BookSelection>
{
    public void Configure(EntityTypeBuilder<BookSelection> b)
    {
        b.HasKey(s => s.Id);
        b.Property(s => s.Title).HasMaxLength(120).IsRequired();
        b.Property(s => s.Notes).HasMaxLength(2000);
        b.Property(s => s.Status).HasConversion<string>().HasMaxLength(30);
        b.Property(s => s.ConcurrencyStamp).IsConcurrencyToken();

        b.HasOne(s => s.CreatedBy).WithMany().HasForeignKey(s => s.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(s => s.WinnerBook).WithMany().HasForeignKey(s => s.WinnerBookId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(s => s.Participants).WithOne(p => p.Selection).HasForeignKey(p => p.SelectionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(s => s.Nominations).WithOne(n => n.Selection).HasForeignKey(n => n.SelectionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(s => s.Votes).WithOne(v => v.Selection).HasForeignKey(v => v.SelectionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(s => s.Results).WithOne(r => r.Selection).HasForeignKey(r => r.SelectionId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(s => s.Status);
        b.HasIndex(s => new { s.ReferenceYear, s.ReferenceMonth });

        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_BookSelections_Month", "\"ReferenceMonth\" BETWEEN 1 AND 12");
            t.HasCheckConstraint("CK_BookSelections_Pages", "\"MinPages\" > 0 AND \"MaxPages\" >= \"MinPages\"");
        });
    }
}

internal sealed class SelectionParticipantConfiguration : IEntityTypeConfiguration<SelectionParticipant>
{
    public void Configure(EntityTypeBuilder<SelectionParticipant> b)
    {
        b.HasKey(p => p.Id);
        b.HasAlternateKey(p => new { p.SelectionId, p.UserId });
        b.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(p => p.HasNominated);
        b.Ignore(p => p.HasVoted);
        b.HasIndex(p => p.UserId);
    }
}

internal sealed class BookNominationConfiguration : IEntityTypeConfiguration<BookNomination>
{
    public void Configure(EntityTypeBuilder<BookNomination> b)
    {
        b.HasKey(n => n.Id);
        b.Property(n => n.Justification).HasMaxLength(1000);
        b.HasOne(n => n.Book).WithMany().HasForeignKey(n => n.BookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Restrict);

        // Somente participantes da seleção podem ter indicações.
        b.HasOne<SelectionParticipant>().WithMany()
            .HasForeignKey(n => new { n.SelectionId, n.UserId })
            .HasPrincipalKey(p => new { p.SelectionId, p.UserId })
            .OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(n => new { n.SelectionId, n.UserId, n.BookId }).IsUnique();
        b.HasIndex(n => new { n.SelectionId, n.BookId });
    }
}

internal sealed class VoteConfiguration : IEntityTypeConfiguration<Vote>
{
    public void Configure(EntityTypeBuilder<Vote> b)
    {
        b.HasKey(v => v.Id);
        b.HasOne(v => v.Book).WithMany().HasForeignKey(v => v.BookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.User).WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Restrict);

        // Somente participantes da seleção podem votar.
        b.HasOne<SelectionParticipant>().WithMany()
            .HasForeignKey(v => new { v.SelectionId, v.UserId })
            .HasPrincipalKey(p => new { p.SelectionId, p.UserId })
            .OnDelete(DeleteBehavior.NoAction);

        // Um voto por posição e um voto por livro em cada cédula.
        b.HasIndex(v => new { v.SelectionId, v.UserId, v.Position }).IsUnique();
        b.HasIndex(v => new { v.SelectionId, v.UserId, v.BookId }).IsUnique();

        b.ToTable(t => t.HasCheckConstraint("CK_Votes_Position", "\"Position\" BETWEEN 1 AND 3"));
    }
}

internal sealed class SelectionResultConfiguration : IEntityTypeConfiguration<SelectionResult>
{
    public void Configure(EntityTypeBuilder<SelectionResult> b)
    {
        b.HasKey(r => r.Id);
        b.HasOne(r => r.Book).WithMany().HasForeignKey(r => r.BookId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.SelectionId, r.BookId }).IsUnique();
        b.HasIndex(r => new { r.SelectionId, r.FinalPosition }).IsUnique();

        b.ToTable(t => t.HasCheckConstraint("CK_SelectionResults_Points",
            "\"TotalPoints\" = \"FirstPlaceVotes\" * 3 + \"SecondPlaceVotes\" * 2 + \"ThirdPlaceVotes\""));
    }
}

internal sealed class BookReviewConfiguration : IEntityTypeConfiguration<BookReview>
{
    public void Configure(EntityTypeBuilder<BookReview> b)
    {
        b.HasKey(r => r.Id);
        b.Property(r => r.Comment).HasMaxLength(BookReview.MaxCommentLength);
        b.HasOne(r => r.Book).WithMany().HasForeignKey(r => r.BookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);

        // Uma avaliação por membro e livro (reenviar atualiza a existente).
        b.HasIndex(r => new { r.BookId, r.UserId }).IsUnique();

        b.ToTable(t => t.HasCheckConstraint("CK_BookReviews_Rating", "\"Rating\" BETWEEN 1 AND 5"));
    }
}
