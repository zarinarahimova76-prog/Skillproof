using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Infrastructure.Persistence;

namespace SkillProof.Infrastructure.Services;

internal sealed class TransactionRunner(AppDbContext db) : ITransactionRunner
{
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        // Вложенный вызов использует уже открытую транзакцию.
        if (db.Database.CurrentTransaction is not null) return await action(ct);

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                var result = await action(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch
            {
                db.ChangeTracker.Clear();
                throw;
            }
        });
    }

    public Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken ct = default) =>
        ExecuteAsync<bool>(async token => { await action(token); return true; }, ct);
}
