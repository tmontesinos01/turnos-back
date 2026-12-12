using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace MYV.Repository.UnitOfWork;

public class UnitOfWork : IUnitOfWork
{
    private const int MaxAttempts = 3;
    private static readonly Random Jitter = new();

    private readonly AppDbContext _db;
    private readonly ILogger<UnitOfWork> _logger;

    public UnitOfWork(AppDbContext db, ILogger<UnitOfWork> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<T> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            try
            {
                var result = await work(ct);
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            }
            catch (Exception ex) when (IsSerializationFailure(ex) && attempt < MaxAttempts)
            {
                _logger.LogWarning(ex, "Serialization failure (40001) on attempt {Attempt}; retrying.", attempt);
                await RollbackSilentlyAsync(tx);
                _db.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt + Jitter.Next(0, 30)), ct);
            }
            catch (Exception ex) when (IsSerializationFailure(ex))
            {
                await RollbackSilentlyAsync(tx);
                _db.ChangeTracker.Clear();
                throw new SerializationRetryExhaustedException(ex);
            }
        }
    }

    public Task ExecuteSerializableAsync(Func<CancellationToken, Task> work, CancellationToken ct = default)
        => ExecuteSerializableAsync<object?>(async c => { await work(c); return null; }, ct);

    private static bool IsSerializationFailure(Exception ex)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            if (e is PostgresException pg && pg.SqlState == PostgresErrorCodes.SerializationFailure)
                return true;
        }
        return false;
    }

    private static async Task RollbackSilentlyAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
    {
        try { await tx.RollbackAsync(); } catch { /* la transacción ya puede estar abortada */ }
    }
}
