using System.Runtime.ExceptionServices;
using Compze.Threading.Tasks;

namespace Compze.Internals.SystemCE;

///<summary>
/// Runs steps one after another, each whatever the steps before it threw, and gathers their failures, the exceptions they throw,<br/>
/// to throw them once every step has run: nothing when none failed, a single failure as itself, and several as one<br/>
/// <see cref="AggregateException"/> holding each, in the order they were gathered. Such as for a disposal that releases each of its<br/>
/// resources even when releasing one of them fails.
///</summary>
///<remarks>
/// .NET's <see cref="Task.WhenAll(IEnumerable{Task})"/> also keeps every failure, but it runs its tasks at once, not one after another,<br/>
/// and an <c>await</c> of it throws only the first failure. This starts each step only once the step before it has ended, as a<br/>
/// teardown must when a step relies on what the steps before it stopped, and throws every failure.
///</remarks>
///<remarks>
/// <see cref="RunEach"/> and <see cref="RunEachAsync"/> run a list of steps and throw their failures. An instance serves where the<br/>
/// steps aren't one list known up front, such as steps that run only on a condition, or that are added while the others run: run<br/>
/// each with <see cref="Run"/> or <see cref="RunAsync"/>, then throw the failures with <see cref="ThrowIfAny"/>. <see cref="Add(Exception)"/><br/>
/// gathers a failure that no step run through it threw, such as one caught elsewhere, to be thrown with the others. An instance is<br/>
/// for steps that run one after another, not at once on several threads.
///</remarks>
public sealed class FailureGatherer
{
   //review-naming: FailureGatherer, with its members RunEach, RunEachAsync, Run, RunAsync, Add, Count and ThrowIfAny, and the parameter
   //   messageIfSeveral: chosen without asking (2026-12-10).

   readonly List<Exception> _failures = [];

   ///<summary>Runs each of <paramref name="steps"/>, in order, each whatever the steps before it threw, then throws their failures, if any:<br/>
   /// a single failure as itself, with the stack trace of where it was thrown, and several as an <see cref="AggregateException"/><br/>
   /// holding each, in the order they were thrown.</summary>
   ///<param name="messageIfSeveral">The message of the <see cref="AggregateException"/> thrown when several steps fail: what was being<br/>
   /// done, such as "The container failed both to stop and to dispose its components."</param>
   ///<param name="steps">The steps to run.</param>
   public static void RunEach(string messageIfSeveral, params IEnumerable<Action> steps)
   {
      var failures = new FailureGatherer();
      foreach(var step in steps) failures.Run(step);
      failures.ThrowIfAny(messageIfSeveral);
   }

   ///<summary>Runs each of <paramref name="steps"/>, in order, each once the step before it has ended, whatever that step threw, then<br/>
   /// throws their failures, if any: a single failure as itself, with the stack trace of where it was thrown, and several as an<br/>
   /// <see cref="AggregateException"/> holding each, in the order they were thrown.</summary>
   ///<param name="messageIfSeveral">The message of the <see cref="AggregateException"/> thrown when several steps fail: what was being<br/>
   /// done, such as "The container failed both to stop and to dispose its components."</param>
   ///<param name="steps">The steps to run.</param>
   public static async Task RunEachAsync(string messageIfSeveral, params IEnumerable<Func<Task>> steps)
   {
      var failures = new FailureGatherer();
      foreach(var step in steps) await failures.RunAsync(step).caf();
      failures.ThrowIfAny(messageIfSeveral);
   }

   ///<summary>How many failures it has gathered so far.</summary>
   public int Count => _failures.Count;

   ///<summary>Runs <paramref name="step"/>, and gathers what it throws instead of throwing it. Returns whether it succeeded: false when it<br/>
   /// threw.</summary>
   public bool Run(Action step)
   {
      try
      {
         step();
         return true;
      }
#pragma warning disable CA1031 // Catching every failure is what it is for: ThrowIfAny throws each, once every step has run.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         _failures.Add(failure);
         return false;
      }
   }

   ///<summary>Runs <paramref name="step"/> and awaits it, and gathers what it throws instead of throwing it. Completes with whether it<br/>
   /// succeeded: false when it threw, whether as it was called or once awaited.</summary>
   public async Task<bool> RunAsync(Func<Task> step)
   {
      try
      {
         await step().caf();
         return true;
      }
#pragma warning disable CA1031 // Catching every failure is what it is for: ThrowIfAny throws each, once every step has run.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         _failures.Add(failure);
         return false;
      }
   }

   ///<summary>Gathers <paramref name="failure"/>, which no step run through it threw, such as one caught elsewhere, to be thrown with the<br/>
   /// failures of the steps.</summary>
   public void Add(Exception failure) => _failures.Add(failure);

   ///<summary>Gathers <paramref name="failures"/>, in their order, which no step run through it threw, such as those of tasks that have<br/>
   /// ended, to be thrown with the failures of the steps.</summary>
   public void Add(IEnumerable<Exception> failures) => _failures.AddRange(failures);

   ///<summary>Throws the failures gathered, if any: a single failure as itself, with the stack trace of where it was thrown, and several<br/>
   /// as an <see cref="AggregateException"/> holding each, in the order they were gathered.</summary>
   ///<param name="messageIfSeveral">The message of the <see cref="AggregateException"/> thrown when several failures were gathered: what<br/>
   /// was being done, such as "The container failed both to stop and to dispose its components."</param>
   public void ThrowIfAny(string messageIfSeveral)
   {
      if(_failures is [var single]) ExceptionDispatchInfo.Throw(single);
      if(_failures.Count > 1) throw new AggregateException(messageIfSeveral, _failures);
   }
}
