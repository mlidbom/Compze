using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Tests.DbPoolLendingTimes;

///<summary>Measures the DbPool's lending of an engine's databases, as tests use it: pools that each reserve a database and return it, one after<br/>
/// another; one pool that reserves many; and many pools at once. Each reservation writes to its database, so that it needs a reset.</summary>
sealed class LendingMeasurements
{
   const int DatabasesOfAContendingPool = 3;

   readonly MeasuredEngine _engine;
   readonly MeasurementOptions _options;
   readonly Durations _theProcesssFirstReservation = new("the process's first reservation");
   readonly Durations _aNewPoolsFirstReservation = new("a new pool's first reservation");
   readonly Durations _returningAPoolOfOneDatabase = new("returning a pool of one database");
   readonly Durations _aPoolsLaterReservation = new("a pool's later reservation");
   readonly Durations _aContendingReservation;
   readonly Durations _returningAContendingPool;
   readonly Durations _aContendingWrite;

   LendingMeasurements(MeasuredEngine engine, MeasurementOptions options)
   {
      _engine = engine;
      _options = options;
      _aContendingReservation = new Durations($"a reservation, {options.ConcurrentPools} pools at once");
      _returningAContendingPool = new Durations($"returning {DatabasesOfAContendingPool} databases, {options.ConcurrentPools} pools at once");
      _aContendingWrite = new Durations($"a write to a reserved database, {options.ConcurrentPools} pools at once");
   }

   ///<summary>Measures, and prints the times.</summary>
   internal static void Report(MeasuredEngine engine, MeasurementOptions options)
   {
      var measurements = new LendingMeasurements(engine, options);
      measurements.ReserveOneDatabaseInEachOfNewPools(measurements._theProcesssFirstReservation, numberOfPools: 1);
      measurements.ReserveOneDatabaseInEachOfNewPools(measurements._aNewPoolsFirstReservation, options.Rounds);
      measurements.ReserveManyDatabasesInOnePool();
      measurements.ReserveFromPoolsAtOnce();

      Console.WriteLine(Durations.ReportHeader);
      foreach(var durations in measurements.All) Console.WriteLine(durations.Report());
      Console.WriteLine($"Reservations per second, {options.ConcurrentPools} pools at once: {measurements._aContendingReservation.Count / options.Duration.TotalSeconds:F1}");
   }

   IEnumerable<Durations> All =>
   [
      _theProcesssFirstReservation, _aNewPoolsFirstReservation, _returningAPoolOfOneDatabase, _aPoolsLaterReservation, _aContendingReservation,
      _returningAContendingPool, _aContendingWrite
   ];

   void ReserveOneDatabaseInEachOfNewPools(Durations firstReservation, int numberOfPools)
   {
      for(var round = 0; round < numberOfPools; round++)
      {
         var container = _engine.NewPoolContainer();
         ReserveAndWrite(container, "the only one", firstReservation);
         _returningAPoolOfOneDatabase.Time(container.Dispose);
      }
   }

   void ReserveManyDatabasesInOnePool()
   {
      using var container = _engine.NewPoolContainer();
      ReserveAndWrite(container, "the first", _aNewPoolsFirstReservation);
      for(var round = 0; round < _options.Rounds; round++) ReserveAndWrite(container, $"later {round}", _aPoolsLaterReservation);
   }

   void ReserveFromPoolsAtOnce()
   {
      var until = DateTime.UtcNow + _options.Duration;
      var pools = Enumerable.Range(0, _options.ConcurrentPools).Select(_ => new Thread(() => ReserveAndReturnUntil(until))).ToList();
      pools.ForEach(it => it.Start());
      pools.ForEach(it => it.Join());

      void ReserveAndReturnUntil(DateTime deadline)
      {
         while(DateTime.UtcNow < deadline)
         {
            var container = _engine.NewPoolContainer();
            for(var database = 0; database < DatabasesOfAContendingPool; database++) ReserveAndWrite(container, $"database {database}", _aContendingReservation, _aContendingWrite);
            _returningAContendingPool.Time(container.Dispose);
         }
      }
   }

   ///<summary>Reserves a database for <paramref name="reservationName"/> and writes to it: a connection opened and a table created, timed by<br/>
   /// <paramref name="write"/> when given, as a test's first use of its database.</summary>
   void ReserveAndWrite(IDependencyInjectionContainer poolContainer, string reservationName, Durations reservation, Durations? write = null)
   {
      var pool = poolContainer.Resolve<DbPool.IDbPool>();
      var connectionString = reservation.Time(() => pool.ConnectionStringFor(reservationName));
      if(write is null) _engine.WriteTo(connectionString);
      else write.Time(() => _engine.WriteTo(connectionString));
   }
}
