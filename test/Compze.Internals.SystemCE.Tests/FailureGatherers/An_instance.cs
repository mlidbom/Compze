using static Compze.Must.MustActions;

namespace Compze.Internals.SystemCE.Tests.FailureGatherers;

public class An_instance : StepsThatSayWhatTheyDid
{
   readonly FailureGatherer _failures = new();

   public class that_has_gathered_nothing_when_told_to_ThrowIfAny : An_instance
   {
      public that_has_gathered_nothing_when_told_to_ThrowIfAny() => _failures.ThrowIfAny(WhatWasBeingDone);

      [XF] public void throws_nothing_and_counts_no_failures() => _failures.Count.Must().Be(0);
   }

   public class running_a_step_that_succeeds_and_then_one_that_throws : An_instance
   {
      readonly bool _whetherTheFirstSucceeded;
      readonly bool _whetherTheSecondSucceeded;

      public running_a_step_that_succeeds_and_then_one_that_throws()
      {
         _whetherTheFirstSucceeded = _failures.Run(First);
         _whetherTheSecondSucceeded = _failures.Run(SecondFails);
      }

      [XF] public void Run_returns_true_for_the_step_that_succeeds() => _whetherTheFirstSucceeded.Must().BeTrue();
      [XF] public void Run_returns_false_for_the_step_that_throws() => _whetherTheSecondSucceeded.Must().BeFalse();
      [XF] public void it_counts_one_failure() => _failures.Count.Must().Be(1);

      [XF] public void ThrowIfAny_throws_that_failure_itself() =>
         Invoking(() => _failures.ThrowIfAny(WhatWasBeingDone)).Must().Throw<ArgumentException>().Which.Must().ReferenceEqual(TheSecondFailure);
   }

   public class running_a_step_that_succeeds_and_then_two_that_throw_asynchronously : An_instance, IAsyncLifetime
   {
      bool _whetherTheFirstSucceeded;
      bool _whetherTheSecondSucceeded;
      bool _whetherTheThirdSucceeded;

      public async ValueTask InitializeAsync()
      {
         _whetherTheFirstSucceeded = await _failures.RunAsync(FirstAsync);
         _whetherTheSecondSucceeded = await _failures.RunAsync(FirstFailsOnceAwaitedAsync);
         _whetherTheThirdSucceeded = await _failures.RunAsync(SecondFailsAsItIsCalled);
      }

      public ValueTask DisposeAsync() => ValueTask.CompletedTask;

      [XF] public void RunAsync_completes_with_true_for_the_step_that_succeeds() => _whetherTheFirstSucceeded.Must().BeTrue();
      [XF] public void RunAsync_completes_with_false_for_the_step_that_fails_once_awaited() => _whetherTheSecondSucceeded.Must().BeFalse();
      [XF] public void RunAsync_completes_with_false_for_the_step_that_throws_as_it_is_called() => _whetherTheThirdSucceeded.Must().BeFalse();
      [XF] public void it_counts_two_failures() => _failures.Count.Must().Be(2);

      [XF] public void ThrowIfAny_throws_an_AggregateException_holding_both_in_the_order_they_were_thrown() =>
         Invoking(() => _failures.ThrowIfAny(WhatWasBeingDone)).Must().Throw<AggregateException>()
                                                               .Which.InnerExceptions.Must().SequenceEqual([TheFirstFailure, TheSecondFailure]);
   }

   public class given_failures_that_no_step_threw_between_the_failures_of_two_steps : An_instance
   {
      readonly InvalidOperationException _caughtElsewhere = new("caught elsewhere");
      readonly ArgumentException _ofATaskThatEnded = new("of a task that ended");
      readonly InvalidOperationException _ofAnotherTaskThatEnded = new("of another task that ended");
      readonly AggregateException _thrown;

      public given_failures_that_no_step_threw_between_the_failures_of_two_steps()
      {
         _failures.Run(FirstFails);
         _failures.Add(_caughtElsewhere);
         _failures.Add([_ofATaskThatEnded, _ofAnotherTaskThatEnded]);
         _failures.Run(SecondFails);
         _thrown = Invoking(() => _failures.ThrowIfAny(WhatWasBeingDone)).Must().Throw<AggregateException>().Which;
      }

      [XF] public void it_counts_them_with_the_failures_of_the_steps() => _failures.Count.Must().Be(5);

      [XF] public void ThrowIfAny_throws_them_with_the_failures_of_the_steps_in_the_order_they_were_gathered() =>
         _thrown.InnerExceptions.Must().SequenceEqual([TheFirstFailure, _caughtElsewhere, _ofATaskThatEnded, _ofAnotherTaskThatEnded, TheSecondFailure]);
   }
}
