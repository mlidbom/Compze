namespace Compze.Internals.SystemCE.Tests;

/// <summary>
/// <see cref="TimeSpanCE.FormatReadable(TimeSpan)"/> shows a time of a minute or more in .NET's constant layout, <c>[d.]hh:mm:ss</c>,<br/>
/// and one of a millisecond or more in seconds, both to the tick,<br/>
/// and a shorter time in microseconds, or in nanoseconds when it is under a microsecond.
/// </summary>
public class When_a_time_span_is_formatted_readably
{
   [XF] public void a_day_and_more_is_shown_in_days_hours_minutes_and_seconds() =>
      (new TimeSpan(days: 3, hours: 2, minutes: 3, seconds: 4, milliseconds: 5) + TimeSpan.FromTicks(6)).FormatReadable().Must().Be("3.02:03:04.005_000_6");

   [XF] public void an_hour_and_more_is_shown_in_hours_minutes_and_seconds() =>
      new TimeSpan(days: 0, hours: 2, minutes: 3, seconds: 4, milliseconds: 500).FormatReadable().Must().Be("02:03:04.500_000_0");

   [XF] public void a_minute_and_a_second_is_shown_in_hours_minutes_and_seconds() =>
      TimeSpan.FromSeconds(61).FormatReadable().Must().Be("00:01:01.000_000_0");

   [XF] public void a_time_just_under_a_minute_is_shown_in_seconds() =>
      (TimeSpan.FromSeconds(59) + TimeSpan.FromTicks(1_234_567)).FormatReadable().Must().Be("59.123_456_7");

   [XF] public void a_millisecond_is_shown_in_seconds() =>
      TimeSpan.FromMilliseconds(1).FormatReadable().Must().Be("00.001_000_0");

   [XF] public void a_time_just_under_a_millisecond_is_shown_in_microseconds() =>
      TimeSpan.FromMicroseconds(999).FormatReadable().Must().Be("999 microseconds");

   [XF] public void a_time_of_a_microsecond_and_a_fraction_is_shown_in_microseconds_with_the_fraction() =>
      TimeSpan.FromTicks(13).FormatReadable().Must().Be("1.3 microseconds");

   [XF] public void a_time_under_a_microsecond_is_shown_in_nanoseconds() =>
      TimeSpan.FromTicks(5).FormatReadable().Must().Be("500 nanoseconds");
}
