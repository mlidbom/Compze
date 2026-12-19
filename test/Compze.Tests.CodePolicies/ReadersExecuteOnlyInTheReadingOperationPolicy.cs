using System.Data.Common;
using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Holds Compze's libraries to executing a query's reader in one place: the reading operation of Compze.Sql.Common's connections,<br/>
/// <c>ICompzeDbConnection.UseReader</c> and <c>UseReaderAsync</c>, which the pools and every other read go through. A statement runs<br/>
/// through <c>UseCommand</c>, and reads nothing.</summary>
///<remarks>Why: the reading operation is where a query is timed until its result begins to arrive, apart from however long its caller<br/>
/// takes to read it, such as a memory image reloading every row; a statement is timed whole. A reader executed inside <c>UseCommand</c><br/>
/// would be timed through its whole read.</remarks>
///<remarks>How: it reads the compiled IL of every method of the library assemblies, and fails on each call to a method of a command that<br/>
/// executes a reader, naming the member it was written in.</remarks>
public static class ReadersExecuteOnlyInTheReadingOperationPolicy
{
   [XF] public static void No_library_executes_a_reader_outside_the_reading_operation()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      ExecutionsOfAReaderIn(AppDomain.CurrentDomain.AllCompzeLibraryTypes())
        .Where(execution => !WhereAReaderMayExecute.Contains(execution.WrittenIn))
        .Select(execution => execution.ToString())
        .Must().SequenceEqual([]);
   }

   ///<summary>Each member <see cref="WhereAReaderMayExecute"/> names still executes a reader: one renamed or removed leaves no exception<br/>
   /// behind for another member of its name.</summary>
   [XF] public static void Each_member_where_a_reader_may_execute_executes_one()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      var whereReadersExecute = ExecutionsOfAReaderIn(AppDomain.CurrentDomain.AllCompzeLibraryTypes()).Select(execution => execution.WrittenIn).ToHashSet(StringComparer.Ordinal);
      WhereAReaderMayExecute.Where(member => !whereReadersExecute.Contains(member)).Must().SequenceEqual([]);
   }

   ///<summary>What the policy reaches: each way to execute a reader, wherever the compiler puts the code that calls it. Without this, a<br/>
   /// change to how the compiler emits lambdas or async methods could blind the policy, and it would pass having found nothing.</summary>
   [XF] public static void It_finds_each_execution_of_a_reader_in_any_member()
   {
      var member = typeof(CodeThatExecutesEachKindOfReader).FullName;
      ExecutionsOfAReaderIn(typeof(CodeThatExecutesEachKindOfReader).AndTheTypesNestedInIt())
        .Select(execution => execution.ToString())
        .Must().SequenceEqual([
            $"{member}.{nameof(CodeThatExecutesEachKindOfReader.ExecutesAReaderAsynchronously)} calls DbCommand.ExecuteReaderAsync(CancellationToken)",
            $"{member}.{nameof(CodeThatExecutesEachKindOfReader.ExecutesAReaderInALambda)} calls DbCommand.ExecuteReader(CommandBehavior)",
            $"{member}.{nameof(CodeThatExecutesEachKindOfReader.ExecutesAReaderInALocalFunction)} calls DbCommand.ExecuteReader()",
            $"{member}.{nameof(CodeThatExecutesEachKindOfReader.ExecutesAReaderOfADriversCommand)} calls SqlCommand.ExecuteReader()"
         ]);
   }

   ///<summary>The members a reader may execute in, as <see cref="MethodBaseBX"/> names the member a body was written in.</summary>
   static readonly IReadOnlySet<string> WhereAReaderMayExecute = new HashSet<string>(StringComparer.Ordinal)
   {
      //The reading operation itself.
      "Compze.Sql.Common._internal.Abstractions.ICompzeDbConnection`2.UseReader",
      "Compze.Sql.Common._internal.Abstractions.ICompzeDbConnection`2.UseReaderAsync",
      //Reads a scalar through a reader, so that a cancellation can interrupt the batch once SQL Server has sent a first result: a statement,
      //which UseCommand times whole, as it does every scalar.
      "Compze.Sql.MicrosoftSql._internal.SqlCommandBX.ExecuteCancellableScalarAsync",
      //Compze.Sql.PostgreSql's command, whose override of how Npgsql executes a reader checks the command, then executes it as Npgsql does.
      "Compze.Sql.PostgreSql._private.CompzeNpgsqlCommand.ExecuteDbDataReader",
      //The same, in the type-id interner's copies of Compze.Sql, Compze.TypeIdentifiers.Sql.*.
      "Compze.TypeIdentifiers.Sql.Common._internal.Abstractions.ICompzeDbConnection`2.UseReader",
      "Compze.TypeIdentifiers.Sql.Common._internal.Abstractions.ICompzeDbConnection`2.UseReaderAsync",
      "Compze.TypeIdentifiers.Sql.PostgreSql._private.CompzeNpgsqlCommand.ExecuteDbDataReader"
   };

   ///<summary>The names of a command's methods that execute a reader: <see cref="DbCommand"/>'s, and those a driver's command declares of its<br/>
   /// own, such as SqlClient's <c>BeginExecuteReader</c>.</summary>
   static readonly IReadOnlySet<string> NamesOfTheMethodsThatExecuteAReader = new HashSet<string>(StringComparer.Ordinal)
   {
      nameof(DbCommand.ExecuteReader), nameof(DbCommand.ExecuteReaderAsync), "ExecuteDbDataReader", "ExecuteDbDataReaderAsync", "BeginExecuteReader"
   };

   const BindingFlags DeclaredByTheType = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   static List<ExecutionOfAReader> ExecutionsOfAReaderIn(IEnumerable<Type> types) =>
   [
      .. types.SelectMany(type => type.GetMethods(DeclaredByTheType).Concat<MethodBase>(type.GetConstructors(DeclaredByTheType)))
              .SelectMany(method => method.MethodsItsBodyCalls()
                                          .Where(ExecutesAReader)
                                          .Select(execution => new ExecutionOfAReader(method.TypeAndMemberItWasWrittenIn(), execution.ReadableSignature())))
              .DistinctBy(execution => execution.ToString())
              .OrderBy(execution => execution.ToString(), StringComparer.Ordinal)
   ];

   static bool ExecutesAReader(MethodBase method) =>
      NamesOfTheMethodsThatExecuteAReader.Contains(method.Name) && method.DeclaringType!.IsAssignableTo(typeof(DbCommand));

   ///<summary>A call that executes a reader, <see cref="Execution"/>, in the member <see cref="WrittenIn"/>.</summary>
   sealed class ExecutionOfAReader(string writtenIn, string execution)
   {
      internal string WrittenIn { get; } = writtenIn;
      string Execution { get; } = execution;
      public override string ToString() => $"{WrittenIn} calls {Execution}";
   }

   ///<summary>Executes a reader in each kind of member the compiler generates code for, for<br/>
   /// <see cref="It_finds_each_execution_of_a_reader_in_any_member"/>. Never run.</summary>
   static class CodeThatExecutesEachKindOfReader
   {
      internal static async Task ExecutesAReaderAsynchronously(DbCommand command) => await (await command.ExecuteReaderAsync(CancellationToken.None)).DisposeAsync();

      internal static Func<DbDataReader> ExecutesAReaderInALambda(DbCommand command) => () => command.ExecuteReader(System.Data.CommandBehavior.SequentialAccess);

      internal static DbDataReader ExecutesAReaderInALocalFunction(DbCommand command)
      {
         return Executes();

         DbDataReader Executes() => command.ExecuteReader();
      }

      internal static DbDataReader ExecutesAReaderOfADriversCommand(Microsoft.Data.SqlClient.SqlCommand command) => command.ExecuteReader();
   }
}
