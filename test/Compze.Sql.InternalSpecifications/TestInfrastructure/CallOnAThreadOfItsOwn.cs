using System.Runtime.ExceptionServices;
using Compze.Contracts;
using Compze.Threading;
using static Compze.Contracts.Contract;

namespace Compze.Sql.InternalSpecifications.TestInfrastructure;

///<summary>A call running on a thread of its own, never the thread pool's, started when this is created, and what it returned or threw.</summary>
sealed class CallOnAThreadOfItsOwn<TResult>
{
   ///<summary>How long <see cref="AwaitOutcome"/> waits for the call to finish.</summary>
   static readonly TimeSpan PatienceForTheOutcome = TimeSpan.FromSeconds(30);

   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   readonly Thread _thread;
   bool _finished;
   TResult _result = default!;
   ExceptionDispatchInfo? _failure;

   internal CallOnAThreadOfItsOwn(Func<TResult> call)
   {
      _thread = new Thread(() => Run(call)) { IsBackground = true, Name = nameof(CallOnAThreadOfItsOwn<>) };
      _thread.Start();
   }

   ///<summary>Whether the call's thread is blocked: waiting, sleeping or joining another thread.</summary>
   internal bool IsBlocked => _thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin);

#pragma warning disable CA1031 // A thread's entry point: the failure is handed to the test, which rethrows it.
   void Run(Func<TResult> call)
   {
      try
      {
         var result = call();
         _monitor.Update(() =>
         {
            _result = result;
            _finished = true;
         });
      }
      catch(Exception failure)
      {
         _monitor.Update(() =>
         {
            _failure = ExceptionDispatchInfo.Capture(failure);
            _finished = true;
         });
      }
   }
#pragma warning restore CA1031

   internal bool TryAwaitFinishing(TimeSpan patience) => _monitor.TryAwait(() => _finished, waitTimeout: new WaitTimeout(patience));

   ///<summary>What the call returned, or the exception it threw, rethrown with its original stack trace, once it has finished.</summary>
   internal TResult AwaitOutcome()
   {
      State.Assert(TryAwaitFinishing(PatienceForTheOutcome), () => $"The call did not finish within {PatienceForTheOutcome}.");
      return Outcome();
   }

   ///<summary>What the call, which has finished, returned, or the exception it threw, rethrown with its original stack trace.</summary>
   internal TResult Outcome() => _monitor.Read(() =>
   {
      State.Assert(_finished);
      _failure?.Throw();
      return _result;
   });
}
