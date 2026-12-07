using System.Globalization;
using Compze.Abstractions.Time;
using Compze.Tests.Infrastructure;
using Compze.Must;

using Compze.xUnitBDD;

namespace Compze.Abstractions.Specifications.Time;

public class DummyTimeSourceTests : UniversalTestBase
{
   [XF] public void FrozenAtUtcNow_captures_the_current_UTC_time_when_it_is_created()
   {
      var before = DateTime.UtcNow.TruncateToMicroseconds();
      var frozen = UtcTimeSource.Test.FrozenAtUtcNow();
      var after = DateTime.UtcNow.TruncateToMicroseconds();

      var captured = frozen.Run(() => UtcTimeSource.UtcNow);
      captured.Must().BeGreaterThanOrEqualTo(before);
      captured.Must().BeLessThanOrEqualTo(after);
   }

   [XF]
   public void FromUtcTime_returns_an_instance_with_UtcTime_equal_to_supplied_value_truncated_to_microsecond_precision()
   {
      var utcNow = DateTime.UtcNow;
      UtcTimeSource.Test.FrozenAtUtc(utcNow).Run(() =>
      {
         UtcTimeSource.UtcNow.Must().Be(utcNow.TruncateToMicroseconds());
      });
   }

   [XF]
   public void Passing_a_parsed_date_to_FromUtcTime_results_in_UtcNow_being_that_date()
   {
      var dateTime = DateTime.Parse("2001-01-01 00:00", CultureInfo.InvariantCulture).ToUniversalTime();
      UtcTimeSource.Test.FrozenAtUtc("2001-01-01 00:00").Run(() =>
      {
         UtcTimeSource.UtcNow.Must().Be(dateTime);
      });
   }
}
