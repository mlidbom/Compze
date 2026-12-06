namespace Compze.Internals.Logging.Specifications;

public class When_the_host_never_chooses_a_backend
{
   const string LoggedLine = "logged with the backend the process started with";

   readonly WrittenToTheConsole _written = WrittenToTheConsole.While(() =>
   {
      CompzeLogger.Backend = TheBackendTheProcessStartedWith.Backend;
      CompzeLogger.For<When_the_host_never_chooses_a_backend>().Warning(LoggedLine);
   });

   [XF] public void a_logged_line_is_written_to_standard_error() => _written.StandardError.Must().Contain(LoggedLine);

   [XF] public void a_logged_line_is_not_written_to_standard_output() => _written.StandardOutput.Must().Satisfy(it => !it.Contains(LoggedLine, StringComparison.Ordinal));
}
