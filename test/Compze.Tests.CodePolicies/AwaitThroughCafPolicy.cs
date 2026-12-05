using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Threading.Tasks;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Enforces that Compze's library code awaits through <c>caf()</c>, never through the BCL's ConfigureAwait methods that caf<br/>
/// replaces, as <c>.claude/rules/path-scoped/csharp-code.md</c> asks of every await in library code: those of <see cref="Task"/>,<br/>
/// <see cref="Task{TResult}"/>, <see cref="ValueTask"/> and <see cref="ValueTask{TResult}"/>, every overload, and the one for the<br/>
/// <see cref="IAsyncDisposable"/> of an <c>await using</c>.</summary>
///<remarks>Why: <c>ConfigureAwait(false)</c> only declines to resume on a captured <see cref="SynchronizationContext"/>, so the code<br/>
/// after the await still runs on whatever thread completed the task, which may be a thread outside the thread pool whose owner never<br/>
/// meant to run it. caf resumes on the thread pool: see <see cref="TaskAwaitableResumingOnTheThreadPool"/>. CA2007 flags an await<br/>
/// configured by nothing, but accepts <c>ConfigureAwait(false)</c>, and without this policy the gap reopened once.</remarks>
///<remarks>How: it reads the compiled IL of every method of the library assemblies, and fails on each call to one of those<br/>
/// ConfigureAwait methods, naming the member it was written in. So a ConfigureAwait in a doc comment or a string is no call, and a<br/>
/// call is found in a lambda, a local function and an async method alike. A call that isn't awaited where it is made, such as one<br/>
/// whose awaitable is returned, fails too: a configured awaitable has no use but to be awaited.<br/>
/// The ConfigureAwait of an <see cref="IAsyncEnumerable{T}"/>, for an <c>await foreach</c>, is left alone: caf has no counterpart<br/>
/// for it.</remarks>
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
      CallsToAConfigureAwaitThatCafReplacesIn(TheTypeAndTheTypesNestedIn(typeof(CodeThatCallsEachConfigureAwaitThatCafReplaces)))
        .Must().SequenceEqual([
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsATaskConfiguredByOptions)} calls Task.ConfigureAwait(ConfigureAwaitOptions)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsATaskOfAResultConfiguredByOptions)} calls Task<Int32>.ConfigureAwait(ConfigureAwaitOptions)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsATaskOfAnAsyncMethod)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsAValueTask)} calls ValueTask.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsAValueTaskOfAResult)} calls ValueTask<Int32>.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsInALambda)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.AwaitsInALocalFunction)} calls Task.ConfigureAwait(Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.DisposesInAnAwaitUsing)} calls TaskAsyncEnumerableExtensions.ConfigureAwait(IAsyncDisposable, Boolean)",
            $"{member}.{nameof(CodeThatCallsEachConfigureAwaitThatCafReplaces.ReturnsATaskConfiguredButNotAwaited)} calls Task.ConfigureAwait(Boolean)"
         ]);
   }

   ///<summary>The netstandard2.0 libraries, which caf can't reach: Compze.Threading and Compze.Internals.SystemCE, where it lives, target<br/>
   /// .NET 11. Their awaits use <c>ConfigureAwait(false)</c>, each with Magnus's approval of 2026-11-28 where it is written: only a<br/>
   /// return follows them.</summary>
   static readonly IReadOnlySet<string> LibrariesCafCanNotReach = new HashSet<string>(StringComparer.Ordinal) { "Compze.Unit", "Compze.Underscore" };

   ///<summary>caf's own awaitables, which are built on the BCL's configured awaiters: each calls ConfigureAwait once, as it is constructed.</summary>
   static readonly IReadOnlySet<Type> CafsAwaitables = new HashSet<Type>
   {
      typeof(TaskAwaitableResumingOnTheThreadPool),
      typeof(TaskAwaitableResumingOnTheThreadPool<>),
      typeof(ValueTaskAwaitableResumingOnTheThreadPool),
      typeof(ValueTaskAwaitableResumingOnTheThreadPool<>)
   };

   ///<summary>The full names of the copies of <see cref="CafsAwaitables"/> that Compze.DbPool keeps, internal to it, since it uses neither<br/>
   /// Compze.Internals.SystemCE nor Compze.Threading's internal caf.</summary>
   static readonly IReadOnlySet<string> DbPoolsCopiesOfCafsAwaitables = new HashSet<string>(StringComparer.Ordinal)
   {
      "Compze.DbPool._internal.Tasks.TaskAwaitableResumingOnTheThreadPool",
      "Compze.DbPool._internal.Tasks.TaskAwaitableResumingOnTheThreadPool`1",
      "Compze.DbPool._internal.Tasks.ValueTaskAwaitableResumingOnTheThreadPool",
      "Compze.DbPool._internal.Tasks.ValueTaskAwaitableResumingOnTheThreadPool`1"
   };

   static bool IsOneOfCafsAwaitables(Type type) => CafsAwaitables.Contains(type) || DbPoolsCopiesOfCafsAwaitables.Contains(type.FullName!);

   static readonly IReadOnlySet<Type> TaskTypes = new HashSet<Type> { typeof(Task), typeof(Task<>), typeof(ValueTask), typeof(ValueTask<>) };

   const BindingFlags DeclaredByTheType = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   static List<string> CallsToAConfigureAwaitThatCafReplacesIn(IEnumerable<Type> types) =>
   [
      .. types.Where(type => !IsOneOfCafsAwaitables(type))
              .SelectMany(type => type.GetMethods(DeclaredByTheType).Concat<MethodBase>(type.GetConstructors(DeclaredByTheType)))
              .SelectMany(method => method.MethodsItsBodyCalls()
                                          .Where(IsAConfigureAwaitThatCafReplaces)
                                          .Select(configureAwait => $"{method.TypeAndMemberItWasWrittenIn()} calls {ReadableSignatureOf(configureAwait)}"))
              .Distinct()
              .Order(StringComparer.Ordinal)
   ];

   static bool IsAConfigureAwaitThatCafReplaces(MethodBase method) =>
      method.Name == nameof(Task.ConfigureAwait)
   && (TaskTypes.Contains(GenericTypeDefinitionOf(method.DeclaringType!))
    || (method.DeclaringType == typeof(TaskAsyncEnumerableExtensions) && method.GetParameters()[0].ParameterType == typeof(IAsyncDisposable)));

   static Type GenericTypeDefinitionOf(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

   ///<summary>Such as <c>Task&lt;Int32&gt;.ConfigureAwait(Boolean)</c>.</summary>
   static string ReadableSignatureOf(MethodBase method) =>
      $"{ReadableNameOf(method.DeclaringType!)}.{method.Name}({string.Join(", ", method.GetParameters().Select(parameter => ReadableNameOf(parameter.ParameterType)))})";

   static string ReadableNameOf(Type type) =>
      type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(ReadableNameOf))}>" : type.Name;

   static IEnumerable<Type> TheTypeAndTheTypesNestedIn(Type outermostType) =>
      outermostType.Assembly.GetTypes().Where(type => IsTheTypeOrNestedIn(type, outermostType));

   static bool IsTheTypeOrNestedIn(Type type, Type outermostType) => type == outermostType || (type.DeclaringType is {} declaringType && IsTheTypeOrNestedIn(declaringType, outermostType));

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

      internal static ConfiguredTaskAwaitable ReturnsATaskConfiguredButNotAwaited() => AnAsyncMethod().ConfigureAwait(false);

      static async Task AnAsyncMethod() => await Task.Yield();
   }
}
