namespace Compze.Must.Specifications;

public class When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process : UniversalTestBase
{
   const string TheScenarioPassed = "Total: 1, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0";

   static Task<string> RunInAChildProcessAsync(string scenario) => ExplicitTestInAChildProcess.RunAsync(typeof(ScenariosThatOnceKilledTheTestProcess), scenario);

   public class that_holds_a_delegate : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_process_survives_and_the_message_describes_the_delegate() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_holding_a_delegate))).Must().Contain(TheScenarioPassed);
   }

   public class that_holds_a_method : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_process_survives_and_the_message_describes_the_method() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_holding_a_method))).Must().Contain(TheScenarioPassed);
   }

   public class that_holds_a_task_that_never_completes : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_assertion_completes_and_the_message_shows_the_status_of_the_task() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_holding_a_task_that_never_completes))).Must().Contain(TheScenarioPassed);
   }

   public class that_holds_a_thread : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_assertion_fails_promptly_and_the_message_describes_the_thread() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_holding_a_thread))).Must().Contain(TheScenarioPassed);
   }

   public class whose_shared_objects_make_its_JSON_immense : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_assertion_fails_promptly_and_the_message_says_the_JSON_grows_too_long() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_whose_shared_objects_make_its_JSON_immense))).Must().Contain(TheScenarioPassed);

      [XF] public async Task DeepEqual_fails_promptly_and_says_it_could_not_compare_the_values_as_their_JSON_grows_too_long() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.DeepEqual_on_two_values_whose_shared_objects_make_their_JSON_immense))).Must().Contain(TheScenarioPassed);
   }

   public class that_is_a_list_of_a_million_objects : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_assertion_fails_promptly_and_the_message_says_the_JSON_grows_too_long() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_list_of_a_million_objects))).Must().Contain(TheScenarioPassed);
   }

   public class that_is_nested_deeper_than_Must_serializes : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_process_survives_and_the_message_says_the_value_nests_too_deep() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_nested_deeper_than_Must_serializes))).Must().Contain(TheScenarioPassed);
   }

   public class that_is_nested_deeper_than_Must_serializes_on_a_thread_with_a_64_megabyte_stack : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_process_survives_and_the_message_says_the_value_nests_too_deep() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_nested_deeper_than_Must_serializes_on_a_thread_with_a_64_megabyte_stack))).Must().Contain(TheScenarioPassed);
   }

   public class with_a_getter_that_throws_800_levels_down : When_a_failing_assertion_shows_a_value_that_once_killed_the_test_process
   {
      [XF] public async Task the_process_survives_and_the_message_shows_what_the_getter_threw() =>
         (await RunInAChildProcessAsync(nameof(ScenariosThatOnceKilledTheTestProcess.a_value_with_a_getter_that_throws_800_levels_down))).Must().Contain(TheScenarioPassed);
   }
}
