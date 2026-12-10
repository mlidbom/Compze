using static Compze.Must.MustActions;

namespace Compze.Internals.SystemCE.Tests.FailureGatherers;

public class RunEachAsync_ : StepsThatSayWhatTheyDid
{
   public class when_every_step_succeeds : RunEachAsync_, IAsyncLifetime
   {
      public async ValueTask InitializeAsync() => await FailureGatherer.RunEachAsync(WhatWasBeingDone, FirstAsync, SecondAsync, ThirdAsync);
      public ValueTask DisposeAsync() => ValueTask.CompletedTask;

      [XF] public void it_starts_each_step_only_once_the_one_before_it_has_ended_and_throws_nothing() =>
         WhatTheStepsDid.Must().SequenceEqual(["first starts", "first ends", "second starts", "second ends", "third starts", "third ends"]);
   }

   public class when_one_step_fails_once_awaited : RunEachAsync_, IAsyncLifetime
   {
      InvalidOperationException _thrown = null!;

      public async ValueTask InitializeAsync() =>
         _thrown = (await InvokingAsync(() => FailureGatherer.RunEachAsync(WhatWasBeingDone, FirstFailsOnceAwaitedAsync, SecondAsync)).Must().ThrowAsync<InvalidOperationException>()).Which;

      public ValueTask DisposeAsync() => ValueTask.CompletedTask;

      [XF] public void it_throws_that_failure_itself() => _thrown.Must().ReferenceEqual(TheFirstFailure);
      [XF] public void the_failure_keeps_the_stack_trace_of_where_the_step_threw_it() => _thrown.StackTrace.Must().Contain(nameof(FirstFailsOnceAwaitedAsync));

      [XF] public void the_step_after_it_starts_once_it_has_ended() =>
         WhatTheStepsDid.Must().SequenceEqual(["first starts", "first ends", "second starts", "second ends"]);
   }

   public class when_one_step_fails_as_it_is_called : RunEachAsync_, IAsyncLifetime
   {
      ArgumentException _thrown = null!;

      public async ValueTask InitializeAsync() =>
         _thrown = (await InvokingAsync(() => FailureGatherer.RunEachAsync(WhatWasBeingDone, FirstAsync, SecondFailsAsItIsCalled, ThirdAsync)).Must().ThrowAsync<ArgumentException>()).Which;

      public ValueTask DisposeAsync() => ValueTask.CompletedTask;

      [XF] public void it_throws_that_failure_itself() => _thrown.Must().ReferenceEqual(TheSecondFailure);
      [XF] public void the_failure_keeps_the_stack_trace_of_where_the_step_threw_it() => _thrown.StackTrace.Must().Contain(nameof(SecondFailsAsItIsCalled));

      [XF] public void the_steps_after_it_run_too() =>
         WhatTheStepsDid.Must().SequenceEqual(["first starts", "first ends", "second starts", "third starts", "third ends"]);
   }

   public class when_several_steps_fail : RunEachAsync_, IAsyncLifetime
   {
      AggregateException _thrown = null!;

      public async ValueTask InitializeAsync() =>
         _thrown = (await InvokingAsync(() => FailureGatherer.RunEachAsync(WhatWasBeingDone, FirstFailsOnceAwaitedAsync, SecondFailsAsItIsCalled, ThirdAsync)).Must().ThrowAsync<AggregateException>()).Which;

      public ValueTask DisposeAsync() => ValueTask.CompletedTask;

      [XF] public void it_throws_an_AggregateException_holding_each_failure_in_the_order_they_were_thrown() =>
         _thrown.InnerExceptions.Must().SequenceEqual([TheFirstFailure, TheSecondFailure]);

      [XF] public void the_AggregateException_says_what_was_being_done() => _thrown.Message.Must().StartWith(WhatWasBeingDone);

      [XF] public void every_step_runs() =>
         WhatTheStepsDid.Must().SequenceEqual(["first starts", "first ends", "second starts", "third starts", "third ends"]);
   }
}
