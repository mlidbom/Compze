using System.Data.Common;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.ResourceAccess;
using static Compze.Must.MustActions;
using MsSqlExceptions = Compze.Sql.MicrosoftSql._internal.SqlExceptions;
using MySqlExceptions = Compze.Sql.MySql._internal.SqlExceptions;
using PgSqlExceptions = Compze.Sql.PostgreSql._internal.SqlExceptions;
using System.Diagnostics;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Sql.InternalSpecifications.Deadlocks;

///<summary>Two transactions deadlock on the server of the sql layer the test runs on, and the server rolls one of them back to<br/>
/// let the other go on: what each sql layer's <c>SqlExceptions.IsDeadlockVictim</c> must recognize by the server's own error code,<br/>
/// so that the tevent store's migrations and a typermedia tommand's handler are run again after a deadlock, and after nothing else.</summary>
///<remarks>Each transaction updates one row, waits until the other has updated its row, then updates the other's row. Each then<br/>
/// waits for a lock the other holds, which only the server can resolve. Which of them it rolls back is the server's choice: SQL<br/>
/// Server and MySQL weigh the transactions, and PostgreSQL rolls back the one that waited long enough to look.</remarks>
public class When_two_transactions_each_update_the_row_the_other_updated_first : UniversalTestBase
{
   const string DomainDatabaseName = "DeadlockDatabase";

   readonly DomainDatabaseOnTheCurrentSqlLayer _database = DomainDatabaseOnTheCurrentSqlLayer.Named(DomainDatabaseName);
   readonly IAwaitableThreadShared<HashSet<int>> _rowsUpdatedFirst = IAwaitableThreadShared.New(new HashSet<int>());
   IReadOnlyList<Exception> _failures = [];

   protected override async Task InitializeAsyncInternal()
   {
      _database.ExecuteNonQuery("DROP TABLE IF EXISTS DeadlockRows");
      _database.ExecuteNonQuery("CREATE TABLE DeadlockRows (Id INT NOT NULL PRIMARY KEY, Amount INT NOT NULL)");
      _database.ExecuteNonQuery("INSERT INTO DeadlockRows (Id, Amount) VALUES (1, 0), (2, 0)");

      Task[] transactions = [OnAThreadOfItsOwn(() => UpdateTheRowsInTheOrder(1, 2)), OnAThreadOfItsOwn(() => UpdateTheRowsInTheOrder(2, 1))];
      await Task.WhenAny(Task.WhenAll(transactions));
      _failures = [..transactions.Where(it => it.IsFaulted).Select(it => it.Exception!.InnerException!)];
   }

   protected override async Task DisposeAsyncInternal() => await _database.DisposeAsync();

   [PCT] public void the_server_rolls_back_one_of_them() => _failures.Select(it => it.Message).Must().HaveCount(1);

   [PCT] public void the_sql_layer_says_the_rolled_back_transaction_was_the_deadlocks_victim() =>
      IsDeadlockVictim(_failures.Single()).Must().BeTrue();

   [PCT] public void the_sql_layer_says_a_primary_key_violation_is_no_deadlocks_victim() =>
      IsDeadlockVictim(Invoking(() => _database.ExecuteNonQuery("INSERT INTO DeadlockRows (Id, Amount) VALUES (1, 0)")).Must().Throw<DbException>().Which).Must().BeFalse();

   void UpdateTheRowsInTheOrder(int firstRow, int secondRow) => TransactionScopeCe.Execute(() =>
   {
      Update(firstRow);
      _rowsUpdatedFirst.Update(it => it.Add(firstRow));
      _rowsUpdatedFirst.Await(it => it.Count == 2);
      Update(secondRow);
   });

   void Update(int row) => _database.ExecuteNonQuery($"UPDATE DeadlockRows SET Amount = Amount + 1 WHERE Id = {row}");

   static Task OnAThreadOfItsOwn(Action transaction) => Task.Factory.StartNew(transaction, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

   static bool IsDeadlockVictim(Exception failure) =>
      TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => MsSqlExceptions.MsSql.IsDeadlockVictim(failure),
         SqlLayer.MySql => MySqlExceptions.MySql.IsDeadlockVictim(failure),
         SqlLayer.PgSql => PgSqlExceptions.PgSql.IsDeadlockVictim(failure),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
}
