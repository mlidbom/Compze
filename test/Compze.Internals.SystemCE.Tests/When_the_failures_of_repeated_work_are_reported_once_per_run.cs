namespace Compze.Internals.SystemCE.Tests;

public class When_the_failures_of_repeated_work_are_reported_once_per_run
{
   readonly List<string> _reported = [];
   readonly IFailuresReportedOncePerRun _failures;

   protected When_the_failures_of_repeated_work_are_reported_once_per_run() =>
      _failures = IFailuresReportedOncePerRun.New(failure => _reported.Add($"failed: {failure.Message}"), () => _reported.Add("recovered"));

   public class and_a_round_fails_three_times_the_same_way : When_the_failures_of_repeated_work_are_reported_once_per_run
   {
      public and_a_round_fails_three_times_the_same_way()
      {
         for(var round = 0; round < 3; round++) _failures.Report(new IOException("The file is locked."));
      }

      [XF] public void the_failure_is_reported_once() => _reported.Must().SequenceEqual(["failed: The file is locked."]);

      public class and_then_fails_another_way : and_a_round_fails_three_times_the_same_way
      {
         public and_then_fails_another_way() => _failures.Report(new IOException("The file is gone."));

         [XF] public void the_other_failure_is_reported_too() => _reported.Must().SequenceEqual(["failed: The file is locked.", "failed: The file is gone."]);
      }

      public class and_then_fails_with_the_same_message_in_a_failure_of_another_type : and_a_round_fails_three_times_the_same_way
      {
         public and_then_fails_with_the_same_message_in_a_failure_of_another_type() => _failures.Report(new UnauthorizedAccessException("The file is locked."));

         [XF] public void that_failure_is_reported_too() => _reported.Must().SequenceEqual(["failed: The file is locked.", "failed: The file is locked."]);
      }

      public class and_then_succeeds_twice : and_a_round_fails_three_times_the_same_way
      {
         public and_then_succeeds_twice()
         {
            _failures.ARoundSucceeded();
            _failures.ARoundSucceeded();
         }

         [XF] public void the_recovery_is_reported_once() => _reported.Must().SequenceEqual(["failed: The file is locked.", "recovered"]);

         public class and_then_fails_the_same_way_again : and_then_succeeds_twice
         {
            public and_then_fails_the_same_way_again() => _failures.Report(new IOException("The file is locked."));

            [XF] public void the_failure_is_reported_again_as_a_new_run() => _reported.Must().SequenceEqual(["failed: The file is locked.", "recovered", "failed: The file is locked."]);
         }
      }
   }

   public class and_rounds_succeed_with_no_failure_before_them : When_the_failures_of_repeated_work_are_reported_once_per_run
   {
      public and_rounds_succeed_with_no_failure_before_them()
      {
         _failures.ARoundSucceeded();
         _failures.ARoundSucceeded();
      }

      [XF] public void nothing_is_reported() => _reported.Must().BeEmpty();
   }

   public class and_no_way_to_report_the_recovery_is_given : When_the_failures_of_repeated_work_are_reported_once_per_run
   {
      readonly IFailuresReportedOncePerRun _failuresWithNoRecoveryReported;

      public and_no_way_to_report_the_recovery_is_given()
      {
         _failuresWithNoRecoveryReported = IFailuresReportedOncePerRun.New(failure => _reported.Add($"failed: {failure.Message}"));
         _failuresWithNoRecoveryReported.Report(new IOException("The file is locked."));
         _failuresWithNoRecoveryReported.ARoundSucceeded();
         _failuresWithNoRecoveryReported.Report(new IOException("The file is locked."));
      }

      [XF] public void the_failures_are_reported_once_for_each_run_and_nothing_of_the_recovery() =>
         _reported.Must().SequenceEqual(["failed: The file is locked.", "failed: The file is locked."]);
   }

   ///<summary>A callback that reports a round from another thread, and waits for it, would wait until its wait timed out were it run under<br/>
   /// the lock that decides each report.</summary>
   public class and_the_failure_s_callback_reports_a_round_that_succeeded_from_another_thread_and_waits_for_it : When_the_failures_of_repeated_work_are_reported_once_per_run
   {
      readonly IFailuresReportedOncePerRun _failuresCallingBackIn;
      bool _theCallbacksWaitEndedWithTheRoundReported;

      public and_the_failure_s_callback_reports_a_round_that_succeeded_from_another_thread_and_waits_for_it()
      {
         _failuresCallingBackIn = IFailuresReportedOncePerRun.New(
            failure =>
            {
               _reported.Add($"failed: {failure.Message}");
#pragma warning disable VSTHRD002 // The callback is synchronous: waiting in it for the other thread is what this specifies.
               _theCallbacksWaitEndedWithTheRoundReported = Task.Run(() => _failuresCallingBackIn!.ARoundSucceeded()).Wait(TimeSpan.FromSeconds(10));
#pragma warning restore VSTHRD002
            },
            () => _reported.Add("recovered"));
         _failuresCallingBackIn.Report(new IOException("The file is locked."));
      }

      [XF] public void the_callback_s_wait_ends_with_the_round_reported() => _theCallbacksWaitEndedWithTheRoundReported.Must().BeTrue();

      [XF] public void the_recovery_is_reported() => _reported.Must().SequenceEqual(["failed: The file is locked.", "recovered"]);
   }
}
