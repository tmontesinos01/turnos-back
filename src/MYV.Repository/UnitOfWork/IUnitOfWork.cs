namespace MYV.Repository.UnitOfWork;

public interface IUnitOfWork
{
    /// <summary>
    /// Ejecuta <paramref name="work"/> dentro de una transacción Serializable, hace SaveChanges y Commit.
    /// Ante PostgresException 40001 reintenta hasta 3 veces; el callback debe recargar las entidades
    /// que valida para que cada reintento reevalúe con datos frescos.
    /// </summary>
    Task<T> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct = default);

    Task ExecuteSerializableAsync(Func<CancellationToken, Task> work, CancellationToken ct = default);
}
