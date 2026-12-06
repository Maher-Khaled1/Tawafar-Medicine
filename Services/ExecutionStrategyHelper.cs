using Microsoft.EntityFrameworkCore;

namespace Tawafar_v1.Services;

/// <summary>
/// Helpers for running retryable EF Core transactions cleanly under <c>EnableRetryOnFailure()</c>.
/// </summary>
internal static class ExecutionStrategyHelper
{
    /// <summary>
    /// Executes <paramref name="operation"/> inside the DbContext's configured execution strategy,
    /// clearing tracked entities before any retry attempt so rolled-back state is never reused.
    /// </summary>
    public static Task<TResult> ExecuteRetryableAsync<TResult>(
        this DbContext context,
        Func<Task<TResult>> operation) =>
        context.ExecuteRetryableAsync(_ => operation(), CancellationToken.None);

    /// <summary>
    /// Executes <paramref name="operation"/> inside the DbContext's configured execution strategy,
    /// clearing tracked entities before any retry attempt so rolled-back state is never reused.
    /// </summary>
    public static Task<TResult> ExecuteRetryableAsync<TResult>(
        this DbContext context,
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        var isRetry = false;
        var strategy = context.Database.CreateExecutionStrategy();

        return strategy.ExecuteAsync(
            async ct =>
            {
                // Clear ChangeTracker on retry so uncommitted/stale tracked entities from a rolled-back attempt are discarded.
                if (isRetry)
                {
                    context.ChangeTracker.Clear();
                }

                isRetry = true;
                return await operation(ct);
            },
            cancellationToken);
    }
}
