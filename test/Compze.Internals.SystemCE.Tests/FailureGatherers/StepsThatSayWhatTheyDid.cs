using System.Runtime.CompilerServices;

namespace Compze.Internals.SystemCE.Tests.FailureGatherers;

///<summary>Steps for a <see cref="FailureGatherer"/> to run, which say in <see cref="WhatTheStepsDid"/> what they did, and two<br/>
/// failures for them to throw.</summary>
public abstract class StepsThatSayWhatTheyDid
{
   protected const string WhatWasBeingDone = "Running the steps of the specification failed in several of them.";

   protected List<string> WhatTheStepsDid { get; } = [];
   protected InvalidOperationException TheFirstFailure { get; } = new("the first failure");
   protected ArgumentException TheSecondFailure { get; } = new("the second failure");

   protected void First() => WhatTheStepsDid.Add("first");
   protected void Second() => WhatTheStepsDid.Add("second");
   protected void Third() => WhatTheStepsDid.Add("third");

   [MethodImpl(MethodImplOptions.NoInlining)]
   protected void FirstFails()
   {
      WhatTheStepsDid.Add("first");
      throw TheFirstFailure;
   }

   [MethodImpl(MethodImplOptions.NoInlining)]
   protected void SecondFails()
   {
      WhatTheStepsDid.Add("second");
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
      WhatTheStepsDid.Add("second starts");
      throw TheSecondFailure;
   }

   ///<summary>A step that takes a while: it says when it starts, awaits, and then says when it ends, so that steps run at once would<br/>
   /// interleave what they say.</summary>
   async Task StepAsync(string step)
   {
      WhatTheStepsDid.Add($"{step} starts");
      await Task.Yield();
      WhatTheStepsDid.Add($"{step} ends");
   }
}
