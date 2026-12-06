namespace Compze.Internals.Logging.Specifications;

public class When_logging_to_the_standard_output_backend
{
   const string LoggedLine = "logged to the standard output backend";

   readonly WrittenToTheConsole _written = WrittenToTheConsole.While(() =>
   {
      CompzeLogger.Backend = ILogBackend.StandardOutput;
      CompzeLogger.For<When_logging_to_the_standard_output_backend>().Warning(LoggedLine);
   });

   [XF] public void the_line_is_written_to_standard_output() => _written.StandardOutput.Must().Contain(LoggedLine);

   [XF] public void the_line_is_not_written_to_standard_error() => _written.StandardError.Must().Satisfy(it => !it.Contains(LoggedLine, StringComparison.Ordinal));
}
