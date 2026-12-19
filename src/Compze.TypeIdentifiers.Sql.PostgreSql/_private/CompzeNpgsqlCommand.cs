using System.Data;
using Compze.Contracts;
using Npgsql;

namespace Compze.TypeIdentifiers.Sql.PostgreSql._private;

///<summary>The command of Compze's PostgreSQL connections: Npgsql's, which refuses to run a text of more than one statement synchronously,<br/>
/// failing at once and naming the command.</summary>
///<remarks>Why: Npgsql sends a command's statements after the first from the thread pool. So a synchronous command of more than one<br/>
/// statement waits for a free pool thread while the caller's thread blocks, and stalls while the pool is busy: in a busy process, for as<br/>
/// long as the pool takes to grow. Compze's own synchronous paths send one statement per command, and this keeps them doing so, on paths<br/>
/// no specification holding the pool runs too, as the document db's writes of 2026-12-03 didn't (topic 0d90b1f6553f49d4ba45313bb623533c).<br/>
/// An asynchronous command of several statements holds no thread while it waits, and runs.</remarks>
///<remarks><see cref="NpgsqlCommand.ExecuteReader(CommandBehavior)"/> isn't virtual, so a call of it on a variable of Npgsql's type isn't<br/>
/// checked: Compze's code calls <see cref="System.Data.Common.DbCommand.ExecuteReader()"/>, which reaches<br/>
/// <see cref="ExecuteDbDataReader"/>, as a code policy holds it to.</remarks>
sealed class CompzeNpgsqlCommand(NpgsqlConnection connection) : NpgsqlCommand(cmdText: null, connection)
{
   public override int ExecuteNonQuery()
   {
      AssertItHoldsOneStatement();
      return base.ExecuteNonQuery();
   }

   public override object? ExecuteScalar()
   {
      AssertItHoldsOneStatement();
      return base.ExecuteScalar();
   }

   protected override System.Data.Common.DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
   {
      AssertItHoldsOneStatement();
      return base.ExecuteDbDataReader(behavior);
   }

   public override void Prepare()
   {
      AssertItHoldsOneStatement();
      base.Prepare();
   }

   void AssertItHoldsOneStatement() =>
      Contract.State.Assert(!PgSqlCommandText.HoldsMoreThanOneStatement(CommandText),
                            $"""
                                   A synchronous PostgreSQL command of more than one statement waits for a free thread-pool thread, since Npgsql sends every statement after the first from the pool: send each statement as a command of its own, or the command asynchronously. The command:
                                   {CommandText}
                                   """);
}
