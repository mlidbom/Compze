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

                          <PgSql|MySql|MsSql> [--rounds <count>] [--concurrent-pools <count>] [--seconds <count>]

                        --rounds            How many pools reserve one database each, one after another, and how many databases one pool
                                            reserves: 30 unless given.
                        --concurrent-pools  How many pools reserve databases at once, each reserving three and returning them, again and again:
                                            16 unless given.
                        --seconds           How long the concurrent pools go on: 30 unless given.
                        """;

   static int Main(string[] args)
   {
      if(args is not [var engineName, ..] || MeasuredEngine.Named(engineName) is not {} engine || !TryReadOptions(args[1..], out var options))
      {
         Console.Error.WriteLine(Usage);
         return 1;
      }

      Console.WriteLine($"Lending databases of {engineName}, {DateTime.Now:yyyy-MM-dd HH:mm}. Times in milliseconds.");
      LendingMeasurements.Report(engine, options);
      return 0;
   }

   static bool TryReadOptions(string[] args, out MeasurementOptions options)
   {
      options = new MeasurementOptions();
      for(var index = 0; index < args.Length; index += 2)
      {
         if(index + 1 >= args.Length || !int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value <= 0) return false;
         switch(args[index])
         {
            case "--rounds": options.Rounds = value; break;
            case "--concurrent-pools": options.ConcurrentPools = value; break;
            case "--seconds": options.Duration = TimeSpan.FromSeconds(value); break;
            default: return false;
         }
      }
      return true;
   }
}
