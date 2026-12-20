using System.Data;
using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;
using Npgsql;

namespace Compze.Tests.CodePolicies;

///<summary>Ensures that synchronous PostgreSQL commands go through the check that rejects commands with more than one<br/>
/// statement: Compze.Internals.Sql.PostgreSql's command, which overrides each synchronous way to run a command but<br/>
/// <see cref="NpgsqlCommand.ExecuteReader(CommandBehavior)"/>, which Npgsql doesn't let it override. A library calls<br/>
/// <see cref="System.Data.Common.DbCommand.ExecuteReader()"/> instead, which reaches the overridden<br/>
/// <c>ExecuteDbDataReader</c>.</summary>
///<remarks>Why: Npgsql sends a command's statements after the first from the thread pool, so a synchronous command of more than one<br/>
/// statement stalls while the pool is busy.<br/>
/// [Regression from today's release: synchronous document-db writes on PostgreSQL need a free pool thread](cloyt:topic?id=0d90b1f6553f49d4ba45313bb623533c).</remarks>
///<remarks>How: it reads the compiled IL of every method of the library assemblies, and fails on each call to that method, naming the<br/>
/// member it was written in.</remarks>
public static class NpgsqlCommandExecuteReaderPolicy
{
   static readonly MethodInfo NpgsqlExecuteReaderMethod = typeof(NpgsqlCommand).GetMethod(nameof(NpgsqlCommand.ExecuteReader), [typeof(CommandBehavior)])!;

   const BindingFlags AllDeclaredMembers = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   [XF] public static void No_library_calls_NpgsqlCommands_own_ExecuteReader()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      AppDomain.CurrentDomain.AllCompzeLibraryTypes()
               .SelectMany(type => type.GetMethods(AllDeclaredMembers).Concat<MethodBase>(type.GetConstructors(AllDeclaredMembers)))
               .Where(method => method.GetCalledMethods().Contains(NpgsqlExecuteReaderMethod))
               .Select(method => $"{method.GetSourceMemberFullName()} calls NpgsqlCommand.ExecuteReader(CommandBehavior)")
               .Distinct()
               .Order(StringComparer.Ordinal)
               .Must().SequenceEqual([]);
   }
}
