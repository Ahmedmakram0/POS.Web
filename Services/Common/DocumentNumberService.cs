using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using POS.Web.Data;

namespace POS.Web.Services.Common;

public interface IDocumentNumberService
{
    /// <summary>
    /// Atomically allocates the next invoice number for the given prefix and date stamp.
    /// Run inside the caller's transaction so the sequence lock is held until commit; concurrent
    /// callers block on the row lock instead of reading the same count.
    /// </summary>
    Task<string> NextAsync(string prefix, string dateStamp);
}

public class DocumentNumberService(ApplicationDbContext db) : IDocumentNumberService
{
    private const int UniqueViolation = 2601; // duplicate key in unique index
    private const int PrimaryKeyViolation = 2627; // duplicate key in PK/unique constraint

    public async Task<string> NextAsync(string prefix, string dateStamp)
    {
        var key = $"{prefix}-{dateStamp}";
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        var next = await TryIncrementAsync(connection, key);
        if (next is null)
        {
            try
            {
                await InsertSequenceAsync(connection, key);
                next = 1;
            }
            catch (SqlException ex) when (ex.Number is UniqueViolation or PrimaryKeyViolation)
            {
                // Another transaction created the row between our UPDATE and INSERT.
                next = await TryIncrementAsync(connection, key)
                    ?? throw new InvalidOperationException($"Unable to allocate document number for '{key}'.");
            }
        }

        return $"{prefix}-{dateStamp}-{next.Value:0000}";
    }

    private async Task<int?> TryIncrementAsync(System.Data.Common.DbConnection connection, string key)
    {
        await using var command = CreateCommand(connection,
            "UPDATE DocumentSequences SET NextValue = NextValue + 1 OUTPUT INSERTED.NextValue WHERE [Key] = @key;");
        command.Parameters.Add(new SqlParameter("@key", key));

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? null : Convert.ToInt32(result);
    }

    private async Task InsertSequenceAsync(System.Data.Common.DbConnection connection, string key)
    {
        await using var command = CreateCommand(connection,
            "INSERT INTO DocumentSequences ([Key], NextValue) VALUES (@key, 1);");
        command.Parameters.Add(new SqlParameter("@key", key));
        await command.ExecuteNonQueryAsync();
    }

    private System.Data.Common.DbCommand CreateCommand(System.Data.Common.DbConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        return command;
    }
}
