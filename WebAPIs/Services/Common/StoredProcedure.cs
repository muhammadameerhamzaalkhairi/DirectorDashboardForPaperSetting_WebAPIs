using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;

namespace WebAPIs.Services.Common;

// * Runs an existing stored procedure that returns one id in its first result set
// ? The project's write procedures open their own transaction and refuse to run inside one,
// ? so they are called on a plain connection with no EF transaction.
public static class StoredProcedure
{
    // * Run a procedure that returns nothing the caller needs
    public static async Task ExecuteAsync(BiitDbContext db, string procedureName, params SqlParameter[] parameters)
    {
        DbConnection connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = procedureName;
            command.CommandType = CommandType.StoredProcedure;
            foreach (SqlParameter parameter in parameters)
            {
                command.Parameters.Add(parameter);
            }

            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public static async Task<int> ExecuteForIdAsync(BiitDbContext db, string procedureName, params SqlParameter[] parameters)
    {
        DbConnection connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = procedureName;
            command.CommandType = CommandType.StoredProcedure;
            foreach (SqlParameter parameter in parameters)
            {
                command.Parameters.Add(parameter);
            }

            object? value = await command.ExecuteScalarAsync();
            if (value == null || value == DBNull.Value)
            {
                throw new InvalidOperationException($"{procedureName} returned no id.");
            }

            return Convert.ToInt32(value);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
