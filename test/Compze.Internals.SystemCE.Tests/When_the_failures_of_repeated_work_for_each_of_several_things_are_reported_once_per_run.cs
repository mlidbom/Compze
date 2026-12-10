namespace Compze.Internals.SystemCE.Tests;

public class When_the_failures_of_repeated_work_for_each_of_several_things_are_reported_once_per_run
{
   const string FileA = "a.txt";
   const string FileB = "b.txt";

   readonly List<string> _reported = [];
   readonly IFailuresReportedOncePerRunForEach<string> _failures;

   protected When_the_failures_of_repeated_work_for_each_of_several_things_are_reported_once_per_run() =>
      _failures = IFailuresReportedOncePerRunForEach.New<string>((file, failure) => _reported.Add($"{file} failed: {failure.Message}"),
                                                                  file => _reported.Add($"{file} recovered"),
                                                                  StringComparer.OrdinalIgnoreCase);

   public class and_the_work_for_two_files_fails_twice_the_same_way : When_the_failures_of_repeated_work_for_each_of_several_things_are_reported_once_per_run
   {
      public and_the_work_for_two_files_fails_twice_the_same_way()
      {
         for(var round = 0; round < 2; round++)
         {
            _failures.Report(FileA, new IOException("The file is locked."));
            _failures.Report(FileB, new IOException("The file is locked."));
         }
      }

      [XF] public void the_failure_is_reported_once_for_each_file() => _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked."]);

      public class and_then_fails_the_same_way_for_a_file_the_comparer_takes_to_be_the_same : and_the_work_for_two_files_fails_twice_the_same_way
      {
         public and_then_fails_the_same_way_for_a_file_the_comparer_takes_to_be_the_same() => _failures.Report("A.TXT", new IOException("The file is locked."));

         [XF] public void nothing_more_is_reported() => _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked."]);
      }

      public class and_then_the_work_for_the_first_file_succeeds_and_the_work_for_the_second_fails_the_same_way_again : and_the_work_for_two_files_fails_twice_the_same_way
      {
         public and_then_the_work_for_the_first_file_succeeds_and_the_work_for_the_second_fails_the_same_way_again()
         {
            _failures.ARoundSucceeded(FileA);
            _failures.Report(FileB, new IOException("The file is locked."));
         }

         [XF] public void only_the_first_file_s_recovery_is_reported() =>
            _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked.", "a.txt recovered"]);
      }

      public class and_then_the_first_file_is_forgotten : and_the_work_for_two_files_fails_twice_the_same_way
      {
         public and_then_the_first_file_is_forgotten() => _failures.Forget(FileA);

         [XF] public void nothing_more_is_reported() => _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked."]);

         public class and_then_the_work_for_both_files_fails_the_same_way_again : and_then_the_first_file_is_forgotten
         {
            public and_then_the_work_for_both_files_fails_the_same_way_again()
            {
               _failures.Report(FileA, new IOException("The file is locked."));
               _failures.Report(FileB, new IOException("The file is locked."));
            }

            [XF] public void the_first_file_s_failure_is_reported_again_as_a_new_run() =>
               _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked.", "a.txt failed: The file is locked."]);
         }

         public class and_then_the_work_for_the_first_file_succeeds : and_then_the_first_file_is_forgotten
         {
            public and_then_the_work_for_the_first_file_succeeds() => _failures.ARoundSucceeded(FileA);

            [XF] public void no_recovery_is_reported() => _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked."]);
         }
      }

      public class and_then_the_work_for_the_second_file_fails_another_way : and_the_work_for_two_files_fails_twice_the_same_way
      {
         public and_then_the_work_for_the_second_file_fails_another_way() => _failures.Report(FileB, new IOException("The file is gone."));

         [XF] public void the_other_failure_is_reported_for_the_second_file() =>
            _reported.Must().SequenceEqual(["a.txt failed: The file is locked.", "b.txt failed: The file is locked.", "b.txt failed: The file is gone."]);
      }
   }

   public class and_the_work_for_a_file_succeeds_with_no_failure_before_it : When_the_failures_of_repeated_work_for_each_of_several_things_are_reported_once_per_run
   {
      public and_the_work_for_a_file_succeeds_with_no_failure_before_it() => _failures.ARoundSucceeded(FileA);

      [XF] public void nothing_is_reported() => _reported.Must().BeEmpty();
   }
}
