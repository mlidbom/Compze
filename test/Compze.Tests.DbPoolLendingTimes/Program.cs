using System.Globalization;
using Compze.DbPool;

namespace Compze.Tests.DbPoolLendingTimes;

///<summary>Measures how long a <see cref="IDbPool"/> takes to lend databases of one SQL engine, by whichever way this build's<br/>
/// provider reserves them, and prints the times. Run from two versions of the DbPool against the same SQL servers, it compares them.</summary>
static class Program
{
   const string Usage = """
                        Measures how long a DbPool takes to lend databases of one SQL engine, and prints the times. Each reservation creates a
                        table in its database, so that the database needs a reset before it is lent again, as a test's does.

                          <PgSql|MySql|MsSql> [--rounds <count>] [--concurrent-pools <count>] [--seconds <count>] [--service <host:port>]

                        --rounds            How many pools reserve one database each, one after another, and how many databases one pool
                                            reserves: 30 unless given.
                        --concurrent-pools  How many pools reserve databases at once, each reserving three and returning them, again and again:
                                            16 unless given.
                        --seconds           How long the concurrent pools go on: 30 unless given.
                        --service           The DbPool service the pools reserve from, such as 127.0.0.1:52817: the one this program's
                                            build property CompzeDbPoolService names unless given, else the one at 7531 of this machine.
                        """;

   ///<summary>The name the build property <c>CompzeDbPoolService</c> goes by in the runtimeconfig.json, where the DbPool's client reads it.</summary>
   const string TheDbPoolServiceSettingsRuntimeName = "Compze.DbPool.Service";

   static int Main(string[] args)
   {
      if(args is not [var engineName, ..] || MeasuredEngine.Named(engineName) is not {} engine || !TryReadOptions(args[1..], out var options))
      {
         Console.Error.WriteLine(Usage);
         return 1;
      }

      if(options.DbPoolService is {} service) AppContext.SetData(TheDbPoolServiceSettingsRuntimeName, service);
      Console.WriteLine($"Lending databases of {engineName}, {DateTime.Now:yyyy-MM-dd HH:mm}, from the DbPool service at {AppContext.GetData(TheDbPoolServiceSettingsRuntimeName) ?? "127.0.0.1:7531"}. Times in milliseconds.");
      LendingMeasurements.Report(engine, options);
      return 0;
   }

   static bool TryReadOptions(string[] args, out MeasurementOptions options)
   {
      options = new MeasurementOptions();
      for(var index = 0; index < args.Length; index += 2)
      {
         if(index + 1 >= args.Length) return false;
         var value = args[index + 1];
         switch(args[index])
         {
            case "--rounds" when IsACount(value, out var rounds): options.Rounds = rounds; break;
            case "--concurrent-pools" when IsACount(value, out var pools): options.ConcurrentPools = pools; break;
            case "--seconds" when IsACount(value, out var seconds): options.Duration = TimeSpan.FromSeconds(seconds); break;
            case "--service": options.DbPoolService = value; break;
            default: return false;
         }
      }
      return true;

      static bool IsACount(string value, out int count) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count > 0;
   }
}
