namespace Compze.Internals.Logging.Specifications;

// These choose the backend, which the whole process shares; the assembly runs its specifications one at a time (SpecificationsShareTheProcessWideLogBackend.cs).
public class When_a_backend_renders_the_message_of_a_log_line
{
   static string RenderedMessageOf(Action<ILogger> log)
   {
      var backend = CapturingLogBackend.Install();
      log(CompzeLogger.For<When_a_backend_renders_the_message_of_a_log_line>().WithLogLevel(LogLevel.Debug));
      return backend.Captured.Single().RenderedMessage;
   }

   [XF] public void a_holes_value_takes_the_place_of_the_hole()
      => RenderedMessageOf(log => { var userId = 42; log.Info($"user {userId} signed in"); })
        .Must().Be("user 42 signed in");

   [XF] public void the_values_fill_the_holes_in_the_order_the_holes_appear()
      => RenderedMessageOf(log => log.Info("{First} then {Second}", ["one", "two"]))
        .Must().Be("one then two");

   [XF] public void a_format_specifier_controls_how_the_value_is_rendered()
      => RenderedMessageOf(log => { var ratio = 0.456; log.Info($"ratio={ratio:F2}"); })
        .Must().Be("ratio=0.46");

   [XF] public void a_positive_alignment_pads_the_value_on_the_left_to_the_width()
      => RenderedMessageOf(log => { var count = 3; log.Info($">{count,5}<"); })
        .Must().Be(">    3<");

   [XF] public void a_negative_alignment_pads_the_value_on_the_right_to_the_width()
      => RenderedMessageOf(log => { var count = 3; log.Info($">{count,-5}<"); })
        .Must().Be(">3    <");

   [XF] public void an_alignment_and_a_format_specifier_apply_together()
      => RenderedMessageOf(log => { var ratio = 0.4567; log.Info($">{ratio,8:F2}<"); })
        .Must().Be(">    0.46<");

   [XF] public void braces_in_a_plain_string_message_are_rendered_as_they_are()
      => RenderedMessageOf(log => log.Info("literal {not a hole}"))
        .Must().Be("literal {not a hole}");

   [XF] public void doubled_braces_in_an_interpolated_message_are_rendered_once()
      // ReSharper disable once RedundantStringInterpolation The $ is deliberate: this specifies the doubled braces of an interpolated message, which reaches the backend through the interpolated-handler overload.
      => RenderedMessageOf(log => log.Info($"literal {{braces}}"))
        .Must().Be("literal {braces}");

   [XF] public void a_null_value_is_rendered_as_open_paren_null_close_paren()
      => RenderedMessageOf(log => { string? value = null; log.Info($"got {value}"); })
        .Must().Be("got (null)");
}
