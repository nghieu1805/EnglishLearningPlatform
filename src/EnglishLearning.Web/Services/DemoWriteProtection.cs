using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MySqlConnector;

namespace EnglishLearning.Web.Services;

// Registered for the whole demo process: anonymous authentication writes also fail closed.
public sealed class DemoWriteProtection : DbCommandInterceptor
{
    private static void Check(DbCommand command, CommandEventData data)
    {
        // Permit only EF-generated LINQ reads. Raw SQL, bulk updates, DDL and
        // stored procedures are blocked regardless of their execution API.
        if (data.CommandSource != CommandSource.LinqQuery
            || !command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Database writes and raw SQL are disabled in Demo Mode.");
    }
    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { Check(command, eventData); return result; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    { Check(command, eventData); return ValueTask.FromResult(result); }
    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        => throw new InvalidOperationException("Database writes are disabled in Demo Mode.");
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Database writes are disabled in Demo Mode.");
    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    { Check(command, eventData); return result; }
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    { Check(command, eventData); return ValueTask.FromResult(result); }
}

public sealed class DemoSaveProtection : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        => throw new InvalidOperationException("Database writes are disabled in Demo Mode.");
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Database writes are disabled in Demo Mode.");
}

// MySQL also enforces read-only transactions on each pooled connection checkout.
// This protects direct ADO.NET commands in addition to the EF guards above.
public sealed class DemoReadOnlyConnection : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (connection is not MySqlConnection) return;
        using var command = connection.CreateCommand();
        command.CommandText = "SET SESSION TRANSACTION READ ONLY";
        command.ExecuteNonQuery();
    }
    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (connection is not MySqlConnection) return;
        await using var command = connection.CreateCommand();
        command.CommandText = "SET SESSION TRANSACTION READ ONLY";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
