namespace ChoppBook.Domain.Enums;

public enum UserRole
{
    Member = 0,
    Admin = 1
}

/// <summary>
/// Estados de uma seleção. A ordem é obrigatória; o cancelamento pode ocorrer a partir de qualquer estado ativo.
/// </summary>
public enum SelectionStatus
{
    AwaitingNominations = 1,
    NominationsCompleted = 2,
    VotingOpen = 3,
    VotingCompleted = 4,
    Finished = 5,
    Cancelled = 6
}

public static class SelectionStatusExtensions
{
    public static bool IsActive(this SelectionStatus status) =>
        status is not (SelectionStatus.Finished or SelectionStatus.Cancelled);

    public static bool AcceptsNominations(this SelectionStatus status) =>
        status is SelectionStatus.AwaitingNominations or SelectionStatus.NominationsCompleted;

    public static bool NominationsRevealed(this SelectionStatus status) =>
        status is SelectionStatus.VotingOpen or SelectionStatus.VotingCompleted or SelectionStatus.Finished;
}
