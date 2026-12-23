using System.Data.Common;
using Compze.DbPool;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The start of an endpoint that was rejected, since types of tessages that it still has to send, handle or publish are gone from its code.</summary>
public sealed class RejectedStart
{
   ///<summary>Awaits <paramref name="start"/> throwing the rejection.</summary>
   internal static async Task<RejectedStart> CatchAsync(Func<Task> start)
   {
      var failure = (await InvokingAsync(start).Must().ThrowAsync<Exception>()).Which;
      while(failure.InnerException is {} cause) failure = cause;
      return new RejectedStart(failure.Message);
   }

   RejectedStart(string message) => Message = message;

   internal string Message { get; }

   ///<summary>The SQL that ends the <see cref="Message"/>.</summary>
   string DeletionScript => Message[(Message.LastIndexOf($"{Environment.NewLine}{Environment.NewLine}", StringComparison.Ordinal) + 2 * Environment.NewLine.Length)..];

   ///<summary>Executes the SQL that the <see cref="Message"/> gives in <paramref name="database"/>, statement by statement, and returns how many rows<br/>
   /// each <c>DELETE</c> deleted.</summary>
   internal IReadOnlyList<int> ExecuteDeletionSql(IReservedDatabase database)
   {
      using var connection = database.OpenConnection();
      ApplyStrictestClientSettings(connection);
      var deletedRows = new List<int>();
      foreach(var statement in DeletionScript.Split(Environment.NewLine))
      {
         var changedRows = Execute(connection, statement);
         if(statement.StartsWith("DELETE ", StringComparison.Ordinal)) deletedRows.Add(changedRows);
      }

      return deletedRows;
   }

   ///<summary>As <see cref="ExecuteDeletionSql"/>, all of it as one command.</summary>
   internal void ExecuteDeletionSqlAsOneCommand(IReservedDatabase database)
   {
      using var connection = database.OpenConnection();
      ApplyStrictestClientSettings(connection);
      Execute(connection, DeletionScript);
   }

   ///<summary>Sets what common clients set as they connect, and under which some deletions fail: SQL Server's <c>sqlcmd</c> sets<br/>
   /// <c>QUOTED_IDENTIFIER</c> off, and then no table with a filtered index can be written to. MySQL Workbench sets safe updates on, and then<br/>
   /// a deletion needs a key.</summary>
   static void ApplyStrictestClientSettings(DbConnection connection) =>
      Execute(connection, TestEnv.SqlLayer.ValueFor(msSql: "SET QUOTED_IDENTIFIER OFF", pgSql: "SELECT 1", mySql: "SET SQL_SAFE_UPDATES = 1"));

   static int Execute(DbConnection connection, string sql)
   {
      using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The SQL is what Compze gives its users to execute.
      command.CommandText = sql;
#pragma warning restore CA2100
      return command.ExecuteNonQuery();
   }
}
