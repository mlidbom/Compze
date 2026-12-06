using System.Globalization;

// ReSharper disable UnusedMember.Global
namespace Compze.Internals.SystemCE;

/// <summary>A collection of extensions to work with timespans</summary>
public static partial class TimeSpanCE
{
   public static TimeSpan MultiplyBy(this TimeSpan @this, double times) => TimeSpan.FromTicks((long)(@this.Ticks * times));

   public static TimeSpan DivideBy(this TimeSpan @this, double divideBy) => TimeSpan.FromTicks((long)(@this.Ticks / divideBy));

   static string ToStringInvariant(this TimeSpan @this, string format) => @this.ToString(format, CultureInfo.InvariantCulture);

   public static string FormatReadable(this TimeSpan? time) => time == null ? "" : time.Value.FormatReadable();

   public static string FormatReadable(this TimeSpan time)
   {
      if(time >= OneMillisecond)
      {
         //bug: ss is the seconds component of the time, 0 to 59, so a time of a minute or more loses its minutes, hours and days:
         //   61 seconds shows as 01.000_000_0. Compze.Utilities' copy, in its specification harness, has the same bug.
         var defaultFormattedWith7SecondDecimalPoints = time.ToStringInvariant(@"ss\.fffffff");

         var parts = defaultFormattedWith7SecondDecimalPoints.Split('.');
         var (integer, decimalPart) = (parts[0], parts[1]);

         // ReSharper disable once ReplaceSubstringWithRangeIndexer
         var d1 = decimalPart.Substring(0, 3);
         var d2 = decimalPart.Substring(3, 3);
         var d3 = decimalPart.Substring(6, 1);

         return $"{integer}.{d1}_{d2}_{d3}";
      }

      return time >= OneMicrosecond
                ? $"{time.TotalMicroseconds.ToString(CultureInfo.InvariantCulture)} microseconds"
                : $"{time.TotalNanoseconds.ToString(CultureInfo.InvariantCulture)} nanoseconds";
   }

   ///<summary>Returns true if the timespan is zero or negative</summary>
   public static bool None(this TimeSpan @this) => @this <= TimeSpan.Zero;
}
