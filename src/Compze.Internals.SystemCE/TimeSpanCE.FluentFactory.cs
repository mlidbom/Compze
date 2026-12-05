

// ReSharper disable UnusedMember.Global
namespace Compze.Internals.SystemCE;

/// <summary>A collection of extensions to work with timespans</summary>
public static partial class TimeSpanCE
{
   static readonly TimeSpan OneMicrosecond = 1.Microseconds();
   //bug: OneMillisecond is one microsecond, so FormatReadable shows a time between a microsecond and a millisecond in milliseconds,
   //   such as 0.5 ms for 500 µs. Compze.Utilities' copy, in its specification harness, has 1.Milliseconds().
   static readonly TimeSpan OneMillisecond = 1.Microseconds();

   const long TicksPerMillisecond = TimeSpan.TicksPerMillisecond; //10000
   const long TicksPerMicroSecond = TicksPerMillisecond / 1000;   //10
   const double MicrosecondsPerTick = 1.0 / TicksPerMicroSecond;  //0.1

   const double TicksPerNanosecond = TicksPerMicroSecond / 1000.0; //0.01
   const double NanosecondsPerTick = 1.0 / TicksPerNanosecond;     //100.0

   static TimeSpan Ticks(this double ticks) => TimeSpan.FromTicks((long)Math.Round(ticks));
   static TimeSpan Ticks(this long ticks) => TimeSpan.FromTicks(ticks);

   static double TotalNanoseconds(this TimeSpan @this) => @this.Ticks * NanosecondsPerTick;

   static TimeSpan Nanoseconds(this double nanoseconds)
   {
      const double minimumNanosecondsForReasonableConversionAccuracy = 500.0;
      if(nanoseconds < minimumNanosecondsForReasonableConversionAccuracy)
      {
         const int accuracyLossPercentage = (int)((1.0 - (minimumNanosecondsForReasonableConversionAccuracy - 50) / minimumNanosecondsForReasonableConversionAccuracy) * 100.0);

         throw new ArgumentException($"{nameof(nanoseconds)} parameter must be no less than {minimumNanosecondsForReasonableConversionAccuracy} or accuracy loss might exceed {accuracyLossPercentage}% due to the accuracy of TimeSpan.");
      }

      return (nanoseconds * TicksPerNanosecond).Ticks();
   }

   public static TimeSpan Nanoseconds(this long nanoseconds) => ((double)nanoseconds).Nanoseconds();

   public static TimeSpan Nanoseconds(this int nanoseconds) => ((double)nanoseconds).Nanoseconds();

   static double TotalMicroseconds(this TimeSpan self) => self.Ticks * MicrosecondsPerTick;

   static TimeSpan Microseconds(this int microseconds) => (microseconds * TicksPerMicroSecond).Ticks();

   /// <summary>Returns a TimeSpan <paramref name="this"/> milliseconds long.</summary>
   public static TimeSpan Milliseconds(this int @this) => TimeSpan.FromMilliseconds(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> milliseconds long.</summary>
   public static TimeSpan Milliseconds(this long @this) => TimeSpan.FromMilliseconds(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> milliseconds long.</summary>
   public static TimeSpan Milliseconds(this double @this) => TimeSpan.FromMilliseconds(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> seconds long.</summary>
   public static TimeSpan Seconds(this int @this) => TimeSpan.FromSeconds(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> seconds long.</summary>
   public static TimeSpan Seconds(this long @this) => TimeSpan.FromSeconds(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> seconds long.</summary>
   public static TimeSpan Seconds(this double @this) => TimeSpan.FromSeconds(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> minutes long.</summary>
   public static TimeSpan Minutes(this int @this) => TimeSpan.FromMinutes(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> minutes long.</summary>
   public static TimeSpan Minutes(this long @this) => TimeSpan.FromMinutes(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> minutes long.</summary>
   public static TimeSpan Minutes(this double @this) => TimeSpan.FromMinutes(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> hours long.</summary>
   public static TimeSpan Hours(this int @this) => TimeSpan.FromHours(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> hours long.</summary>
   public static TimeSpan Hours(this long @this) => TimeSpan.FromHours(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> hours long.</summary>
   public static TimeSpan Hours(this double @this) => TimeSpan.FromHours(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> days long.</summary>
   public static TimeSpan Days(this int @this) => TimeSpan.FromDays(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> days long.</summary>
   public static TimeSpan Days(this long @this) => TimeSpan.FromDays(@this);

   /// <summary>Returns a TimeSpan <paramref name="this"/> days long.</summary>
   public static TimeSpan Days(this double @this) => TimeSpan.FromDays(@this);

}