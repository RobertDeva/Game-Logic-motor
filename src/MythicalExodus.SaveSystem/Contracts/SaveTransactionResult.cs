namespace MythicalExodus.SaveSystem.Contracts;

public enum SaveTransactionStatus
{
    Committed = 1,
    RevisionConflict = 2
}

/// <summary>Outcome of one all-or-nothing save transaction.</summary>
public sealed record SaveTransactionResult(SaveTransactionStatus Status, long? NewRevision)
{
    public bool IsCommitted => Status is SaveTransactionStatus.Committed;
}
