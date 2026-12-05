using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Keeps Compze's libraries off the synchronous waits that, on .NET 11, now and then miss a cancellation: the waits that wait on a<br/>
/// <see cref="ManualResetEventSlim"/> while they observe a <see cref="CancellationToken"/>. Such a wait checks the token before it takes the<br/>
/// lock it waits under, so a cancellation that wakes its waiters in between wakes no one, and the wait goes on until its timeout, or for<br/>
/// good. Compze.Threading waits through a wait of its own instead, which observes the token by a task the token completes.</summary>
///<remarks>Why: the in-process monitor's synchronous condition wait missed its cancellation on CI, and waited 30 seconds for its timeout<br/>
/// (topic 1e4d8aa91ae14cc6a245309336387b5c). The race needs the waiting thread to stall within a few instructions, so no specification can<br/>
/// make it happen every time: this policy is what finds each such wait.</remarks>
///<remarks>How: it reads the compiled IL of every method of the library assemblies, and fails on each call to an overload with a<br/>
/// <see cref="CancellationToken"/> parameter of <see cref="ManualResetEventSlim.Wait()"/>, <see cref="Task.Wait()"/>,<br/>
/// <see cref="Task.WaitAll(Task[])"/>, <see cref="Task.WaitAny(Task[])"/>, <see cref="CountdownEvent.Wait()"/> or<br/>
/// <see cref="Barrier.SignalAndWait()"/>, each of which waits on a ManualResetEventSlim that observes the token.<br/>
/// <see cref="SemaphoreSlim"/>'s waits, and those built on them such as BlockingCollection's, check the token under the lock they wait<br/>
/// under, and miss nothing.</remarks>
public static class SynchronousWaitsThatMissCancellationsPolicy
{
   [XF] public static void No_library_calls_a_synchronous_wait_that_can_miss_its_cancellation()
   {
      //todo: dotnet/runtime#129083 moved ManualResetEventSlim.Wait's check of its CancellationToken out of the lock it waits under, in .NET 11.
      //   Once a .NET release fixes it, this policy goes, and so can Compze.Threading's SynchronousWaitCE.
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      CallsToAWaitThatCanMissItsCancellationIn(AppDomain.CurrentDomain.AllCompzeLibraryTypes()).Must().SequenceEqual([]);
   }

   ///<summary>What the policy reaches: each of those waits, wherever the compiler puts the code that calls it. Without this, a change to the<br/>
   /// waits' overloads could blind the policy, and it would pass having found nothing.</summary>
   [XF] public static void It_finds_each_call_to_a_synchronous_wait_that_can_miss_its_cancellation()
   {
      var member = typeof(CodeThatCallsEachWaitThatCanMissItsCancellation).FullName;
      CallsToAWaitThatCanMissItsCancellationIn(typeof(CodeThatCallsEachWaitThatCanMissItsCancellation).AndTheTypesNestedInIt())
        .Must().SequenceEqual([
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.SignalsAndWaitsAtABarrier)} calls Barrier.SignalAndWait(CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.SignalsAndWaitsAtABarrier)} calls Barrier.SignalAndWait(Int32, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.SignalsAndWaitsAtABarrier)} calls Barrier.SignalAndWait(TimeSpan, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForACountdownEvent)} calls CountdownEvent.Wait(CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForACountdownEvent)} calls CountdownEvent.Wait(Int32, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForACountdownEvent)} calls CountdownEvent.Wait(TimeSpan, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAManualResetEventSlim)} calls ManualResetEventSlim.Wait(CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAManualResetEventSlim)} calls ManualResetEventSlim.Wait(Int32, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAManualResetEventSlim)} calls ManualResetEventSlim.Wait(TimeSpan, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForATask)} calls Task.Wait(CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForATask)} calls Task.Wait(Int32, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForATask)} calls Task.Wait(TimeSpan, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForATaskOfAResultInALambda)} calls Task.Wait(CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAllTasks)} calls Task.WaitAll(IEnumerable<Task>, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAllTasks)} calls Task.WaitAll(Task[], CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAllTasks)} calls Task.WaitAll(Task[], Int32, CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAnyTask)} calls Task.WaitAny(Task[], CancellationToken)",
            $"{member}.{nameof(CodeThatCallsEachWaitThatCanMissItsCancellation.WaitsForAnyTask)} calls Task.WaitAny(Task[], Int32, CancellationToken)"
         ]);
   }

   ///<summary>The types whose synchronous waits that take a <see cref="CancellationToken"/> wait on a <see cref="ManualResetEventSlim"/> that<br/>
   /// observes it, with the names of those waits.</summary>
   static readonly IReadOnlyList<(Type Type, string Wait)> WaitsThroughAManualResetEventSlim =
   [
      (typeof(ManualResetEventSlim), nameof(ManualResetEventSlim.Wait)),
      (typeof(Task), nameof(Task.Wait)),
      (typeof(Task), nameof(Task.WaitAll)),
      (typeof(Task), nameof(Task.WaitAny)),
      (typeof(CountdownEvent), nameof(CountdownEvent.Wait)),
      (typeof(Barrier), nameof(Barrier.SignalAndWait))
   ];

   static readonly IReadOnlySet<MethodInfo> WaitsThatCanMissTheirCancellation =
      WaitsThroughAManualResetEventSlim.SelectMany(it => it.Type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                                                           .Where(method => method.Name == it.Wait && method.GetParameters().Any(parameter => parameter.ParameterType == typeof(CancellationToken))))
                                       .ToHashSet();

   const BindingFlags DeclaredByTheType = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   static List<string> CallsToAWaitThatCanMissItsCancellationIn(IEnumerable<Type> types) =>
   [
      .. types.SelectMany(type => type.GetMethods(DeclaredByTheType).Concat<MethodBase>(type.GetConstructors(DeclaredByTheType)))
              .SelectMany(method => method.MethodsItsBodyCalls()
                                          .OfType<MethodInfo>()
                                          .Where(WaitsThatCanMissTheirCancellation.Contains)
                                          .Select(wait => $"{method.TypeAndMemberItWasWrittenIn()} calls {wait.ReadableSignature()}"))
              .Distinct()
              .Order(StringComparer.Ordinal)
   ];

   ///<summary>Calls each synchronous wait that can miss its cancellation, for<br/>
   /// <see cref="It_finds_each_call_to_a_synchronous_wait_that_can_miss_its_cancellation"/>. Never run.</summary>
#pragma warning disable VSTHRD002 //rationale:violation-approved:Magnus-2026-12-05: This code exists to call each synchronous wait the policy forbids, Task's among them, so that the policy's own test finds them; it never runs.
   static class CodeThatCallsEachWaitThatCanMissItsCancellation
   {
      internal static void WaitsForAManualResetEventSlim(ManualResetEventSlim manualResetEvent, CancellationToken cancellationToken)
      {
         manualResetEvent.Wait(cancellationToken);
         manualResetEvent.Wait(1, cancellationToken);
         manualResetEvent.Wait(TimeSpan.Zero, cancellationToken);
      }

      internal static void WaitsForATask(Task task, CancellationToken cancellationToken)
      {
         task.Wait(cancellationToken);
         task.Wait(1, cancellationToken);
         task.Wait(TimeSpan.Zero, cancellationToken);
      }

      internal static void WaitsForAllTasks(Task[] tasks, CancellationToken cancellationToken)
      {
         Task.WaitAll(tasks, cancellationToken);
         Task.WaitAll(tasks, 1, cancellationToken);
         Task.WaitAll(tasks.AsEnumerable(), cancellationToken);
      }

      internal static void WaitsForAnyTask(Task[] tasks, CancellationToken cancellationToken)
      {
         Task.WaitAny(tasks, cancellationToken);
         Task.WaitAny(tasks, 1, cancellationToken);
      }

      internal static void WaitsForACountdownEvent(CountdownEvent countdownEvent, CancellationToken cancellationToken)
      {
         countdownEvent.Wait(cancellationToken);
         countdownEvent.Wait(1, cancellationToken);
         countdownEvent.Wait(TimeSpan.Zero, cancellationToken);
      }

      internal static void SignalsAndWaitsAtABarrier(Barrier barrier, CancellationToken cancellationToken)
      {
         barrier.SignalAndWait(cancellationToken);
         barrier.SignalAndWait(1, cancellationToken);
         barrier.SignalAndWait(TimeSpan.Zero, cancellationToken);
      }

      internal static Action WaitsForATaskOfAResultInALambda(Task<int> task, CancellationToken cancellationToken) => () => task.Wait(cancellationToken);
   }
#pragma warning restore VSTHRD002
}
