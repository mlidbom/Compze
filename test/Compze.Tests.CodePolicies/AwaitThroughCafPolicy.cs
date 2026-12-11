using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Threading.Tasks;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Enforces that Compze's library code awaits through <c>caf()</c>, never through the BCL's ConfigureAwait methods that caf<br/>
/// replaces, as <c>.claude/rules/path-scoped/csharp-code.md</c> asks of every await in library code: those of <see cref="Task"/>,<br/>
/// <see cref="Task{TResult}"/>, <see cref="ValueTask"/> and <see cref="ValueTask{TResult}"/>, every overload, the one for the<br/>
/// <see cref="IAsyncDisposable"/> of an <c>await using</c>, and those for what an <c>await foreach</c> enumerates: of an<br/>
/// <see cref="IAsyncEnumerable{T}"/>, and of the <see cref="ConfiguredCancelableAsyncEnumerable{T}"/> that its <c>WithCancellation</c> gives.</summary>
///<remarks>Why: <c>ConfigureAwait(false)</c> only declines to resume on a captured <see cref="SynchronizationContext"/>, so the code<br/>
/// after the await still runs on whatever thread completed the task, which may be a thread outside the thread pool whose owner never<br/>
/// meant to run it. caf resumes on the thread pool: see <see cref="TaskAwaitableResumingOnTheThreadPool"/>. CA2007 flags an await<br/>
/// configured by nothing, but accepts <c>ConfigureAwait(false)</c>, and without this policy the gap reopened once.</remarks>
///<remarks>How: it reads the compiled IL of every method of the library assemblies, and fails on each call to one of those<br/>
/// ConfigureAwait methods, naming the member it was written in. So a ConfigureAwait in a doc comment or a string is no call, and a<br/>
/// call is found in a lambda, a local function and an async method alike. A call that isn't awaited where it is made, such as one<br/>
/// whose awaitable is returned, fails too: a configured awaitable has no use but to be awaited.</remarks>
public static class AwaitThroughCafPolicy
{
   [XF] public static void No_library_calls_a_ConfigureAwait_that_caf_replaces()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      var librariesThatAwaitThroughCaf = CompzeRepository.LibraryProjectNames.Except(LibrariesCafCanNotReach).ToHashSet(StringComparer.Ordinal);

      CallsToAConfigureAwaitThatCafReplacesIn(AppDomain.CurrentDomain.AllCompzeAssemblies()
                                                       .Where(assembly => librariesThatAwaitThroughCaf.Contains(assembly.GetName().Name!))
                                                       .SelectMany(assembly => assembly.GetTypes()))
        .Must().SequenceEqual([]);
   }

   ///<summary>What the policy reaches: each of those ConfigureAwait methods, wherever the compiler puts the code that calls it, awaited<br/>
   /// or not. Without this, a change to how the compiler emits awaits could blind the policy, and it would pass having found nothing.</summary>
   [XF] public static void It_finds_each_call_to_a_ConfigureAwait_that_caf_replaces_in_any_member_whether_awaited_or_not()
   {
      var member = typeof(CodeThatCallsEachConfigureAwaitThatCafReplaces).FullName;
      CallsToAConfigureAwaitThatCafReplacesIn(typeof(CodeThatCallsEachConfigureAwaitThatCafReplaces).AndTheTypesNestedInIt())
        .Must().SequenceEqual([
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsATaskConfiguredByOptions)} calls Task.ConfigureAwait(ConfigureAwaitOptions)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsATaskOfAResultConfiguredByOptions)} calls Task<Int32>.ConfigureAwait(ConfigureAwaitOptions)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsATaskOfAnAsyncMethod)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsAValueTask)} calls ValueTask.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsAValueTaskOfAResult)} calls ValueTask<Int32>.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsInALambda)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsInALocalFunction)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.DisposesInAnAwaitUsing)} calls TaskAsyncEnumerableExtensions.ConfigureAwait(IAsyncDisposable, Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.EnumeratesInAnAwaitForeach)} calls TaskAsyncEnumerableExtensions.ConfigureAwait(IAsyncEnumerable<Int32>, Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.EnumeratesWithACancellationTokenInAnAwaitForeach)} calls ConfiguredCancelableAsyncEnumerable<Int32>.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.ReturnsATaskConfiguredButNotAwaited)} calls Task.ConfigureAwait(Boolean)"
         ]);
   }

   ///<summary>The netstandard2.0 libraries, which caf can't reach: Compze.Threading, where it lives, targets<br/>
   /// .NET 11. Their awaits use <c>ConfigureAwait(false)</c>, each with Magnus's approval of 2026-11-28 where it is written: only a<br/>
   /// return follows them.</summary>
   ///<remarks>And the code fixes, Compze.TypeIdentifiers.CodeFixes and Compze.Teventive.CodeFixes, which an IDE or dotnet format loads<br/>
   /// with Roslyn's assemblies and none of Compze's: they target netstandard2.0 too, and have nothing beside them to carry caf. Their<br/>
   /// awaits use <c>ConfigureAwait(false)</c>, as Roslyn's own code fixes do.</remarks>
   static readonly IReadOnlySet<string> LibrariesCafCanNotReach =
      new HashSet<string>(StringComparer.Ordinal)
      {
         "Compze.Unit", "Compze.Underscore",
         //rationale:violation-approved:Magnus-2026-12-11: every await in the two code-fix assemblies uses ConfigureAwait(false),
         //   not caf, which can't reach them: "If they literally cannot use caf they don't have to".
         "Compze.TypeIdentifiers.CodeFixes", "Compze.Teventive.CodeFixes"
      };

   ///<summary>caf's own awaitables, which are built on the BCL's configured awaiters: each calls ConfigureAwait once, as it is constructed.</summary>
   static readonly IReadOnlySet<Type> CafsAwaitables = new HashSet<Type>
   {
      typeof(TaskAwaitableResumingOnTheThreadPool),
      typeof(TaskAwaitableResumingOnTheThreadPool<>),
      typeof(ValueTaskAwaitableResumingOnTheThreadPool),
      typeof(ValueTaskAwaitableResumingOnTheThreadPool<>),
      typeof(AsyncEnumerableResumingOnTheThreadPool<>)
   };

   static bool IsOneOfCafsAwaitables(Type type) => CafsAwaitables.Contains(type);

   ///<summary>The types whose ConfigureAwait methods caf replaces, each of them: the tasks', the one of what <c>WithCancellation</c><br/>
   /// gives an <c>await foreach</c>, and <see cref="TaskAsyncEnumerableExtensions"/>' for an <c>await using</c> and an<br/>
   /// <c>await foreach</c>.</summary>
   static readonly IReadOnlySet<Type> TypesWhoseConfigureAwaitCafReplaces = new HashSet<Type>
   {
      typeof(Task), typeof(Task<>), typeof(ValueTask), typeof(ValueTask<>), typeof(ConfiguredCancelableAsyncEnumerable<>), typeof(TaskAsyncEnumerableExtensions)
   };

   const BindingFlags DeclaredByTheType = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   static List<string> CallsToAConfigureAwaitThatCafReplacesIn(IEnumerable<Type> types) =>
   [
      .. types.Where(type => !IsOneOfCafsAwaitables(type))
              .SelectMany(type => type.GetMethods(DeclaredByTheType).Concat<MethodBase>(type.GetConstructors(DeclaredByTheType)))
              .SelectMany(method => method.MethodsItsBodyCalls()
                                          .Where(IsAConfigureAwaitThatCafReplaces)
                                          .Select(configureAwait => $"{method.TypeAndMemberItWasWrittenIn()} calls {configureAwait.ReadableSignature()}"))
              .Distinct()
              .Order(StringComparer.Ordinal)
   ];

   static bool IsAConfigureAwaitThatCafReplaces(MethodBase method) =>
      method.Name == nameof(Task.ConfigureAwait) && TypesWhoseConfigureAwaitCafReplaces.Contains(GenericTypeDefinitionOf(method.DeclaringType!));

   static Type GenericTypeDefinitionOf(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

   ///<summary>Calls each ConfigureAwait that caf replaces, in each kind of member the compiler generates code for, for<br/>
   /// <see cref="It_finds_each_call_to_a_ConfigureAwait_that_caf_replaces_in_any_member_whether_awaited_or_not"/>. Never run.</summary>
   static class CodeThatCallsEachConfigureAwaitThatCafReplaces
   {
      internal static async Task AwaitsATaskOfAnAsyncMethod() => await AnAsyncMethod().ConfigureAwait(false);

      internal static async Task AwaitsATaskConfiguredByOptions() => await AnAsyncMethod().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

      internal static async Task<int> AwaitsATaskOfAResultConfiguredByOptions() => await Task.FromResult(1).ConfigureAwait(ConfigureAwaitOptions.None);

      internal static async Task AwaitsAValueTask() => await ValueTask.CompletedTask.ConfigureAwait(false);

      internal static async Task<int> AwaitsAValueTaskOfAResult() => await ValueTask.FromResult(1).ConfigureAwait(false);

      internal static Func<Task> AwaitsInALambda() => async () => await AnAsyncMethod().ConfigureAwait(false);

      internal static Task AwaitsInALocalFunction()
      {
         return Awaits();

         static async Task Awaits() => await AnAsyncMethod().ConfigureAwait(false);
      }

      internal static async Task DisposesInAnAwaitUsing()
      {
         await using var stream = new MemoryStream().ConfigureAwait(false);
      }

      internal static async Task EnumeratesInAnAwaitForeach()
      {
         await foreach(var _ in AnAsyncIterator().ConfigureAwait(false)) {}
      }

      internal static async Task EnumeratesWithACancellationTokenInAnAwaitForeach(CancellationToken cancellation)
      {
         await foreach(var _ in AnAsyncIterator().WithCancellation(cancellation).ConfigureAwait(false)) {}
      }

      internal static ConfiguredTaskAwaitable ReturnsATaskConfiguredButNotAwaited() => AnAsyncMethod().ConfigureAwait(false);

      static async Task AnAsyncMethod() => await Task.Yield();

      static async IAsyncEnumerable<int> AnAsyncIterator()
      {
         await Task.Yield();
         yield return 1;
      }
   }
}
