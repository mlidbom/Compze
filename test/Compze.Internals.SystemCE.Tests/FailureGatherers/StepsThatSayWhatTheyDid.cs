using System.Runtime.CompilerServices;

namespace Compze.Internals.SystemCE.Tests.FailureGatherers;

///<summary>Steps for a <see cref="FailureGatherer"/> to run, which say in <see cref="WhatTheStepsDid"/> what they did, and two<br/>
/// failures for them to throw.</summary>
public abstract class StepsThatSayWhatTheyDid
{
   protected const string WhatWasBeingDone = "Running the steps of the specification failed in several of them.";

   readonly List<string> _whatTheStepsDid = [];
   protected IReadOnlyList<string> WhatTheStepsDid => _whatTheStepsDid;
   protected InvalidOperationException TheFirstFailure { get; } = new("the first failure");
   protected ArgumentException TheSecondFailure { get; } = new("the second failure");

   protected void First() => _whatTheStepsDid.Add("first");
   protected void Second() => _whatTheStepsDid.Add("second");
   protected void Third() => _whatTheStepsDid.Add("third");

   [MethodImpl(MethodImplOptions.NoInlining)]
   protected void FirstFails()
   {
      _whatTheStepsDid.Add("first");
      throw TheFirstFailure;
   }

   [MethodImpl(MethodImplOptions.NoInlining)]
   protected void SecondFails()
   {
      _whatTheStepsDid.Add("second");
      throw TheSecondFailure;
   }

   protected Task FirstAsync() => StepAsync("first");
   protected Task SecondAsync() => StepAsync("second");
   protected Task ThirdAsync() => StepAsync("third");

   [MethodImpl(MethodImplOptions.NoInlining)]
   protected async Task FirstFailsOnceAwaitedAsync()
   {
      await StepAsync("first");
      throw TheFirstFailure;
   }

   ///<summary>Throws as it is called, before it has a task to return.</summary>
   [MethodImpl(MethodImplOptions.NoInlining)]
   protected Task SecondFailsAsItIsCalled()
   {
      _whatTheStepsDid.Add("second starts");
      throw TheSecondFailure;
   }

   ///<summary>A step that takes a while: it says when it starts, awaits, and then says when it ends, so that steps run at once would<br/>
   /// interleave what they say.</summary>
   async Task StepAsync(string step)
   {
      _whatTheStepsDid.Add($"{step} starts");
      await Task.Yield();
      _whatTheStepsDid.Add($"{step} ends");
   }
}
