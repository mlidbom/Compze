using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Threading.Tasks;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Enforces that Compze's library code awaits through <c>caf()</c>, never through the BCL's ConfigureAwait methods that caf<br/>
/// replaces, as <c>.claude/rules/path-scoped/csharp-code.md</c> requires of every await in library code: those of <see cref="Task"/>,<br/>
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
      var librariesRequiringCaf = CompzeRepository.LibraryProjectNames.Except(LibrariesWithoutCafSupport).ToHashSet(StringComparer.Ordinal);

      FindConfigureAwaitCallsReplacedByCaf(AppDomain.CurrentDomain.AllCompzeAssemblies()
                                                       .Where(assembly => librariesRequiringCaf.Contains(assembly.GetName().Name!))
                                                       .SelectMany(assembly => assembly.GetTypes()))
        .Must().SequenceEqual([]);
   }

   ///<summary>What the policy reaches: each of those ConfigureAwait methods, wherever the compiler puts the code that calls it, awaited<br/>
   /// or not. Without this, a change to how the compiler emits awaits could blind the policy, and it would pass having found nothing.</summary>
   [XF] public static void It_finds_each_call_to_a_ConfigureAwait_that_caf_replaces_in_any_member_whether_awaited_or_not()
   {
      var member = typeof(ConfigureAwaitCallSamples).FullName;
      FindConfigureAwaitCallsReplacedByCaf(typeof(ConfigureAwaitCallSamples).GetSelfAndNestedTypes())
        .Must().SequenceEqual([
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitTaskConfiguredWithOptions)} calls Task.ConfigureAwait(ConfigureAwaitOptions)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitTaskConfiguredWithOptionsAndResult)} calls Task<Int32>.ConfigureAwait(ConfigureAwaitOptions)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitTaskFromAsyncMethod)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitValueTask)} calls ValueTask.ConfigureAwait(Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitValueTaskWithResult)} calls ValueTask<Int32>.ConfigureAwait(Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitWithinLambda)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.AwaitWithinLocalFunction)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.DisposeWithAwaitUsing)} calls TaskAsyncEnumerableExtensions.ConfigureAwait(IAsyncDisposable, Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.EnumerateWithAwaitForeach)} calls TaskAsyncEnumerableExtensions.ConfigureAwait(IAsyncEnumerable<Int32>, Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.EnumerateWithAwaitForeachAndCancellation)} calls ConfiguredCancelableAsyncEnumerable<Int32>.ConfigureAwait(Boolean)",
            $"{member}.{nameof(ConfigureAwaitCallSamples.ReturnUnawaitedConfiguredTask)} calls Task.ConfigureAwait(Boolean)"
         ]);
   }

   ///<summary>The code fix, Compze.Teventive.CodeFixes, which an IDE or dotnet format loads with Roslyn's assemblies and none of<br/>
   /// Compze's: it targets netstandard2.0, which cannot use caf, as Compze.Threading, where caf lives, targets .NET 11, and it has<br/>
   /// no dependency that provides caf. Its awaits use <c>ConfigureAwait(false)</c>, as Roslyn's own code fixes do.</summary>
   static readonly IReadOnlySet<string> LibrariesWithoutCafSupport =
      new HashSet<string>(StringComparer.Ordinal)
      {
         //rationale:violation-approved:Magnus-2026-12-11: every await in the code-fix assembly uses ConfigureAwait(false),
         //   not caf, which can't reach it: "If they literally cannot use caf they don't have to".
         "Compze.Teventive.CodeFixes"
      };

   ///<summary>caf's own awaitables, which are built on the BCL's configured awaiters: each calls ConfigureAwait once, as it is constructed.</summary>
   static readonly IReadOnlySet<Type> CafAwaitableTypes = new HashSet<Type>
   {
      typeof(TaskAwaitableResumingOnTheThreadPool),
      typeof(TaskAwaitableResumingOnTheThreadPool<>),
      typeof(ValueTaskAwaitableResumingOnTheThreadPool),
      typeof(ValueTaskAwaitableResumingOnTheThreadPool<>),
      typeof(AsyncEnumerableResumingOnTheThreadPool<>)
   };

   static bool IsCafAwaitable(Type type) => CafAwaitableTypes.Contains(type);

   ///<summary>The types whose ConfigureAwait methods caf replaces, each of them: the tasks', the one of what <c>WithCancellation</c><br/>
   /// gives an <c>await foreach</c>, and <see cref="TaskAsyncEnumerableExtensions"/>' for an <c>await using</c> and an<br/>
   /// <c>await foreach</c>.</summary>
   static readonly IReadOnlySet<Type> ConfigureAwaitDeclaringTypes = new HashSet<Type>
   {
      typeof(Task), typeof(Task<>), typeof(ValueTask), typeof(ValueTask<>), typeof(ConfiguredCancelableAsyncEnumerable<>), typeof(TaskAsyncEnumerableExtensions)
   };

   const BindingFlags AllDeclaredMembers = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   static List<string> FindConfigureAwaitCallsReplacedByCaf(IEnumerable<Type> types) =>
   [
      .. types.Where(type => !IsCafAwaitable(type))
              .SelectMany(type => type.GetMethods(AllDeclaredMembers).Concat<MethodBase>(type.GetConstructors(AllDeclaredMembers)))
              .SelectMany(method => method.GetCalledMethods()
                                          .Where(IsConfigureAwaitReplacedByCaf)
                                          .Select(configureAwait => $"{method.GetSourceMemberFullName()} calls {configureAwait.ReadableSignature()}"))
              .Distinct()
              .Order(StringComparer.Ordinal)
   ];

   static bool IsConfigureAwaitReplacedByCaf(MethodBase method) =>
      method.Name == nameof(Task.ConfigureAwait) && ConfigureAwaitDeclaringTypes.Contains(GetGenericTypeDefinitionOrSelf(method.DeclaringType!));

   static Type GetGenericTypeDefinitionOrSelf(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

   ///<summary>Calls each ConfigureAwait that caf replaces, in each kind of member the compiler generates code for, for<br/>
   /// <see cref="It_finds_each_call_to_a_ConfigureAwait_that_caf_replaces_in_any_member_whether_awaited_or_not"/>. Never run.</summary>
   static class ConfigureAwaitCallSamples
   {
      internal static async Task AwaitTaskFromAsyncMethod() => await YieldAsync().ConfigureAwait(false);

      internal static async Task AwaitTaskConfiguredWithOptions() => await YieldAsync().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

      internal static async Task<int> AwaitTaskConfiguredWithOptionsAndResult() => await Task.FromResult(1).ConfigureAwait(ConfigureAwaitOptions.None);

      internal static async Task AwaitValueTask() => await ValueTask.CompletedTask.ConfigureAwait(false);

      internal static async Task<int> AwaitValueTaskWithResult() => await ValueTask.FromResult(1).ConfigureAwait(false);

      internal static Func<Task> AwaitWithinLambda() => async () => await YieldAsync().ConfigureAwait(false);

      internal static Task AwaitWithinLocalFunction()
      {
         return AwaitTaskAsync();

         static async Task AwaitTaskAsync() => await YieldAsync().ConfigureAwait(false);
      }

      internal static async Task DisposeWithAwaitUsing()
      {
         await using var stream = new MemoryStream().ConfigureAwait(false);
      }

      internal static async Task EnumerateWithAwaitForeach()
      {
         await foreach(var _ in YieldNumberAsync().ConfigureAwait(false)) {}
      }

      internal static async Task EnumerateWithAwaitForeachAndCancellation(CancellationToken cancellation)
      {
         await foreach(var _ in YieldNumberAsync().WithCancellation(cancellation).ConfigureAwait(false)) {}
      }

      internal static ConfiguredTaskAwaitable ReturnUnawaitedConfiguredTask() => YieldAsync().ConfigureAwait(false);

      static async Task YieldAsync() => await Task.Yield();

      static async IAsyncEnumerable<int> YieldNumberAsync()
      {
         await Task.Yield();
         yield return 1;
      }
   }
}
