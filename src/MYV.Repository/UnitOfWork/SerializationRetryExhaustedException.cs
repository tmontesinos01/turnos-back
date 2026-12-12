namespace MYV.Repository.UnitOfWork;

/// <summary>
/// Se agotaron los reintentos de una transacción Serializable (error 40001 persistente).
/// Los servicios la convierten en ConflictException (HTTP 409).
/// </summary>
public class SerializationRetryExhaustedException : Exception
{
    public SerializationRetryExhaustedException(Exception inner)
        : base("The transaction could not be serialized after multiple retries.", inner) { }
}
