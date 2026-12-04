using Compze.Contracts;

namespace Compze.Abstractions.Time.Testing;

///<summary>A UTC clock for tests. Set <see cref="UtcNow"/> to move time for every thread that reads this clock.</summary>
public sealed class ManualUtcTimeSource : IUtcTimeTimeSource
{
   long _ticks;
   internal event Action? Changed;

   public ManualUtcTimeSource(DateTime utcNow)
   {
      //review-naming: ManualUtcTimeSource is a clock shared by the test and its workers, with the time chosen by the test.
      UtcNow = utcNow;
   }

   ///<summary>The most recently set UTC time, truncated to the whole microseconds Compze's persistence layers share.</summary>
   public DateTime UtcNow
   {
      get => new(Interlocked.Read(ref _ticks), DateTimeKind.Utc);
      set
      {
         Argument.Assert(value.Kind == DateTimeKind.Utc);
         Interlocked.Exchange(ref _ticks, value.TruncateToMicroseconds().Ticks);
         Changed?.Invoke();
      }
   }
}
