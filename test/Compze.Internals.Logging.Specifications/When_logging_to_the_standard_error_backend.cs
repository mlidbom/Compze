namespace Compze.Internals.Logging.Specifications;

public class When_logging_to_the_standard_error_backend
{
   static WrittenToTheConsole Written(Action<ILogger> log) => WrittenToTheConsole.While(() =>
   {
      CompzeLogger.Backend = ILogBackend.StandardError;
      log(CompzeLogger.For<When_logging_to_the_standard_error_backend>().WithLogLevel(LogLevel.Debug));
   });

   static string Capture(Action<ILogger> log) => Written(log).StandardError;

   [XF] public void the_line_is_written_to_standard_error()
      => Written(log => log.Warning("logged to the standard error backend"))
        .StandardError.Must().Contain("logged to the standard error backend");

   [XF] public void the_line_is_not_written_to_standard_output()
      => Written(log => log.Warning("logged to the standard error backend"))
        .StandardOutput.Must().Satisfy(it => !it.Contains("logged to the standard error backend", StringComparison.Ordinal));

   [XF] public void a_template_with_a_single_hole_substitutes_the_holes_value_into_the_rendered_text()
      => Capture(log => { var userId = 42; log.Info($"user {userId} signed in"); })
        .Must().Contain("user 42 signed in");

   [XF] public void a_format_specifier_controls_how_the_value_is_rendered()
      => Capture(log => { var ratio = 0.456; log.Info($"ratio={ratio:F2}"); })
        .Must().Contain("ratio=0.46");

   [XF] public void a_positive_alignment_right_pads_the_value_to_the_specified_width()
      => Capture(log => { var count = 3; log.Info($">{count,5}<"); })
        .Must().Contain(">    3<");

   [XF] public void a_negative_alignment_left_pads_the_value_to_the_specified_width()
      => Capture(log => { var count = 3; log.Info($">{count,-5}<"); })
        .Must().Contain(">3    <");

   [XF] public void alignment_and_format_specifier_combine_correctly()
      => Capture(log => { var ratio = 0.4567; log.Info($">{ratio,8:F2}<"); })
        .Must().Contain(">    0.46<");

   [XF] public void braces_in_a_plain_string_message_appear_unchanged_in_the_output()
      => Capture(log => log.Info("literal {not a hole}"))
        .Must().Contain("literal {not a hole}");

   [XF] public void doubled_braces_in_an_interpolated_message_without_holes_appear_once_in_the_output()
      => Capture(log => log.Info($"literal {{braces}}"))
        .Must().Contain("literal {braces}");

   [XF] public void a_template_with_no_holes_renders_as_the_literal_text()
      // ReSharper disable once RedundantStringInterpolation The $ is deliberate: this spec verifies that a no-holes interpolated template renders as literal text via the interpolated-handler overload.
      => Capture(log => log.Info($"just a literal"))
        .Must().Contain("just a literal");

   [XF] public void null_values_render_as_the_literal_text_open_paren_null_close_paren()
      => Capture(log => { string? value = null; log.Info($"got {value}"); })
        .Must().Contain("got (null)");
}
