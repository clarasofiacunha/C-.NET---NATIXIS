namespace PersonalFinance.Application.Abstractions.Persistence;

public class PersistenceException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}

public sealed class PersistenceConcurrencyException(Exception innerException)
    : PersistenceException("The data was changed concurrently.", innerException)
{
}

public enum PersistenceConstraintViolationKind
{
    Unique,
    ForeignKey
}

public sealed class PersistenceConstraintViolationException(
    PersistenceConstraintViolationKind kind,
    string? constraintName,
    Exception innerException)
    : PersistenceException("A database constraint was violated.", innerException)
{
    public PersistenceConstraintViolationKind Kind { get; } = kind;
    public string? ConstraintName { get; } = constraintName;
}
