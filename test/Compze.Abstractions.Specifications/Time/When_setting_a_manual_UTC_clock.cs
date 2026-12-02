using Compze.Abstractions.Time.Testing;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.Abstractions.Specifications.Time;

public class When_setting_a_manual_UTC_clock
{
   [XF] public async Task another_thread_reads_the_new_time_to_whole_microseconds()
   {
      var start = DateTime.UnixEpoch;
      var clock = new ManualUtcTimeSource(start);
      clock.UtcNow = start.AddTicks(27);
      (await Task.Run(() => clock.UtcNow)).Must().Be(start.AddTicks(20));
   }
}
