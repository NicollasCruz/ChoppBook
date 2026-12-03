using ChoppBook.Domain.Common;

namespace ChoppBook.Domain.Entities;

/// <summary>Avaliação de um livro lido pelo clube: nota de 1 a 5 e comentário opcional. Uma por membro e livro.</summary>
public class BookReview
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxCommentLength = 2000;

    public Guid Id { get; set; }
    public Guid BookId { get; set; }
    public Book Book { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public static BookReview Create(Guid bookId, Guid userId, int rating, string? comment, DateTime now)
    {
        var review = new BookReview { Id = Guid.NewGuid(), BookId = bookId, UserId = userId, CreatedAt = now };
        review.Update(rating, comment, now);
        return review;
    }

    public void Update(int rating, string? comment, DateTime now)
    {
        if (rating is < MinRating or > MaxRating)
            throw new DomainException("invalid_rating", $"A nota deve ser um número inteiro de {MinRating} a {MaxRating}.");

        var trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (trimmed is { Length: > MaxCommentLength })
            throw new DomainException("comment_too_long", $"O comentário pode ter no máximo {MaxCommentLength} caracteres.");

        Rating = rating;
        Comment = trimmed;
        UpdatedAt = now;
    }
}
