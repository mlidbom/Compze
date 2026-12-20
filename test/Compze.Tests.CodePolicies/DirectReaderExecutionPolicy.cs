using System.Data.Common;
using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Holds Compze's libraries to executing no query's reader of their own: every read goes through the reading operation of<br/>
/// Compze.Internals.Sql.Common's connections, <c>ICompzeDbConnection.UseReader</c> and <c>UseReaderAsync</c>, in the fproj Compze.Infrastructure,<br/>
/// which polices its own side. A statement runs through <c>UseCommand</c>, and reads nothing.</summary>
///<remarks>Why: the reading operation is where a query is timed until its result begins to arrive, apart from however long its caller<br/>
/// takes to read it, such as a memory image reloading every row; a statement is timed whole. A reader executed inside <c>UseCommand</c><br/>
/// would be timed through its whole read.</remarks>
///<remarks>How: it reads the compiled IL of every method of the library assemblies, and fails on each call to a method of a command that<br/>
/// executes a reader, naming the member it was written in.</remarks>
public static class DirectReaderExecutionPolicy
{
   [XF] public static void No_library_executes_a_reader_outside_the_reading_operation()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      FindReaderExecutions(AppDomain.CurrentDomain.AllCompzeLibraryTypes())
        .Select(execution => execution.ToString())
        .Must().SequenceEqual([]);
   }

   ///<summary>What the policy reaches: each way to execute a reader, wherever the compiler puts the code that calls it. Without this, a<br/>
   /// change to how the compiler emits lambdas or async methods could blind the policy, and it would pass having found nothing.</summary>
   [XF] public static void It_finds_each_execution_of_a_reader_in_any_member()
   {
      var member = typeof(ReaderExecutionSamples).FullName;
      FindReaderExecutions(typeof(ReaderExecutionSamples).GetSelfAndNestedTypes())
        .Select(execution => execution.ToString())
        .Must().SequenceEqual([
            $"{member}.{nameof(ReaderExecutionSamples.ExecuteReaderAsync)} calls DbCommand.ExecuteReaderAsync(CancellationToken)",
            $"{member}.{nameof(ReaderExecutionSamples.ExecuteReaderInLambda)} calls DbCommand.ExecuteReader(CommandBehavior)",
            $"{member}.{nameof(ReaderExecutionSamples.ExecuteReaderInLocalFunction)} calls DbCommand.ExecuteReader()",
            $"{member}.{nameof(ReaderExecutionSamples.ExecuteReaderWithDriverCommand)} calls SqlCommand.ExecuteReader()"
         ]);
   }

   ///<summary>The names of a command's methods that execute a reader: <see cref="DbCommand"/>'s, and those a driver's command declares of its<br/>
   /// own, such as SqlClient's <c>BeginExecuteReader</c>.</summary>
   static readonly IReadOnlySet<string> ReaderExecutionMethodNames = new HashSet<string>(StringComparer.Ordinal)
   {
      nameof(DbCommand.ExecuteReader), nameof(DbCommand.ExecuteReaderAsync), "ExecuteDbDataReader", "ExecuteDbDataReaderAsync", "BeginExecuteReader"
   };

   const BindingFlags AllDeclaredMembers = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   static List<ReaderExecution> FindReaderExecutions(IEnumerable<Type> types) =>
   [
      .. types.SelectMany(type => type.GetMethods(AllDeclaredMembers).Concat<MethodBase>(type.GetConstructors(AllDeclaredMembers)))
              .SelectMany(method => method.GetCalledMethods()
                                          .Where(IsReaderExecutionMethod)
                                          .Select(execution => new ReaderExecution(method.GetSourceMemberFullName(), execution.ReadableSignature())))
              .DistinctBy(execution => execution.ToString())
              .OrderBy(execution => execution.ToString(), StringComparer.Ordinal)
   ];

   static bool IsReaderExecutionMethod(MethodBase method) =>
      ReaderExecutionMethodNames.Contains(method.Name) && method.DeclaringType!.IsAssignableTo(typeof(DbCommand));

   ///<summary>A call that executes a reader, <see cref="Execution"/>, in the member <see cref="SourceMember"/>.</summary>
   sealed class ReaderExecution(string sourceMember, string execution)
   {
      internal string SourceMember { get; } = sourceMember;
      string Execution { get; } = execution;
      public override string ToString() => $"{SourceMember} calls {Execution}";
   }

   ///<summary>Executes a reader in each kind of member the compiler generates code for, for<br/>
   /// <see cref="It_finds_each_execution_of_a_reader_in_any_member"/>. Never run.</summary>
   static class ReaderExecutionSamples
   {
      internal static async Task ExecuteReaderAsync(DbCommand command) => await (await command.ExecuteReaderAsync(CancellationToken.None)).DisposeAsync();

      internal static Func<DbDataReader> ExecuteReaderInLambda(DbCommand command) => () => command.ExecuteReader(System.Data.CommandBehavior.SequentialAccess);

      internal static DbDataReader ExecuteReaderInLocalFunction(DbCommand command)
      {
         return Executes();

         DbDataReader Executes() => command.ExecuteReader();
      }

      internal static DbDataReader ExecuteReaderWithDriverCommand(Microsoft.Data.SqlClient.SqlCommand command) => command.ExecuteReader();
   }
}
