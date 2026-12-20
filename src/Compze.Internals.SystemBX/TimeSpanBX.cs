// ReSharper disable UnusedMember.Global
namespace Compze.Internals.SystemBX;

/// <summary>A collection of extensions to work with timespans</summary>
public static partial class TimeSpanBX
{
   public static TimeSpan MultiplyBy(this TimeSpan @this, double times)
   {
      //refactor: TimeSpan's * operator with a double does this as well, since .NET Core 2.0. Its callers could use it, and then
      //   it is public, so removing it waits for Magnus's word.
      return TimeSpan.FromTicks((long)(@this.Ticks * times));
   }

   public static TimeSpan DivideBy(this TimeSpan @this, double divideBy)
   {
      //refactor: TimeSpan's / operator with a double does this as well, since .NET Core 2.0. Its callers could use it, and then
      //   it is public, so removing it waits for Magnus's word.
      return TimeSpan.FromTicks((long)(@this.Ticks / divideBy));
   }

   public static string FormatReadable(this TimeSpan? time) => time == null ? "" : time.Value.FormatReadable();

   /// <summary>
   /// Formats <paramref name="time"/> for a person to read, to the tick, with the fraction of a second in groups of three digits:<br/>
   /// a time of a minute or more as <c>[d.]hh:mm:ss.fff_fff_f</c>, the layout of .NET's constant format for a <see cref="TimeSpan"/>,<br/>
   /// a time of a millisecond or more as <c>ss.fff_fff_f</c>,<br/>
   /// and a shorter time in microseconds, or in nanoseconds when it is under a microsecond.
   /// </summary>
   public static string FormatReadable(this TimeSpan time)
   {
      if(time >= OneMillisecond)
         return $"{time.ToStringInvariant(GetWholeSecondsFormat())}.{FormatGroupedFractionalSeconds()}";

      return time >= OneMicrosecond
                ? $"{time.TotalMicroseconds.ToStringInvariant()} microseconds"
                : $"{time.TotalNanoseconds.ToStringInvariant()} nanoseconds";

      string GetWholeSecondsFormat() => time.Days > 0 ? @"d\.hh\:mm\:ss"
                                     : time >= OneMinute ? @"hh\:mm\:ss"
                                     : "ss";

      string FormatGroupedFractionalSeconds()
      {
         var sevenDigitFraction = time.ToStringInvariant("fffffff");
         return $"{sevenDigitFraction[..3]}_{sevenDigitFraction[3..6]}_{sevenDigitFraction[6..]}";
      }
   }

   ///<summary>Returns true if the timespan is zero or negative</summary>
   public static bool None(this TimeSpan @this) => @this <= TimeSpan.Zero;
}
