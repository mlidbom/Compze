namespace Compze.Internals.SystemCE.Tests;

/// <summary>
/// <see cref="TimeSpanCE.FormatReadable(TimeSpan)"/> shows a time of a millisecond or more in seconds, to the tick,<br/>
/// and a shorter time in microseconds, or in nanoseconds when it is under a microsecond.
/// </summary>
public class When_a_time_span_is_formatted_readably
{
   [XF] public void a_millisecond_is_shown_in_seconds() =>
      TimeSpan.FromMilliseconds(1).FormatReadable().Must().Be("00.001_000_0");

   [XF] public void a_time_just_under_a_millisecond_is_shown_in_microseconds() =>
      TimeSpan.FromMicroseconds(999).FormatReadable().Must().Be("999 microseconds");

   [XF] public void a_time_of_a_microsecond_and_a_fraction_is_shown_in_microseconds_with_the_fraction() =>
      TimeSpan.FromTicks(13).FormatReadable().Must().Be("1.3 microseconds");

   [XF] public void a_time_under_a_microsecond_is_shown_in_nanoseconds() =>
      TimeSpan.FromTicks(5).FormatReadable().Must().Be("500 nanoseconds");
}
