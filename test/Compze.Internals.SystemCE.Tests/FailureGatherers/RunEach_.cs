using static Compze.Must.MustActions;

namespace Compze.Internals.SystemCE.Tests.FailureGatherers;

public class RunEach_ : StepsThatSayWhatTheyDid
{
   public class when_every_step_succeeds : RunEach_
   {
      public when_every_step_succeeds() => FailureGatherer.RunEach(WhatWasBeingDone, First, Second, Third);

      [XF] public void it_runs_each_step_in_order_and_throws_nothing() => WhatTheStepsDid.Must().SequenceEqual(["first", "second", "third"]);
   }

   public class when_one_step_fails : RunEach_
   {
      readonly ArgumentException _thrown;

      public when_one_step_fails() =>
         _thrown = Invoking(() => FailureGatherer.RunEach(WhatWasBeingDone, First, SecondFails, Third)).Must().Throw<ArgumentException>().Which;

      [XF] public void it_throws_that_failure_itself() => _thrown.Must().ReferenceEqual(TheSecondFailure);
      [XF] public void the_failure_keeps_the_stack_trace_of_where_the_step_threw_it() => _thrown.StackTrace.Must().Contain(nameof(SecondFails));
      [XF] public void the_steps_after_it_run_too() => WhatTheStepsDid.Must().SequenceEqual(["first", "second", "third"]);
   }

   public class when_several_steps_fail : RunEach_
   {
      readonly AggregateException _thrown;

      public when_several_steps_fail() =>
         _thrown = Invoking(() => FailureGatherer.RunEach(WhatWasBeingDone, FirstFails, SecondFails, Third)).Must().Throw<AggregateException>().Which;

      [XF] public void it_throws_an_AggregateException_holding_each_failure_in_the_order_they_were_thrown() =>
         _thrown.InnerExceptions.Must().SequenceEqual([TheFirstFailure, TheSecondFailure]);

      [XF] public void the_AggregateException_says_what_was_being_done() => _thrown.Message.Must().StartWith(WhatWasBeingDone);
      [XF] public void every_step_runs() => WhatTheStepsDid.Must().SequenceEqual(["first", "second", "third"]);
   }
}
