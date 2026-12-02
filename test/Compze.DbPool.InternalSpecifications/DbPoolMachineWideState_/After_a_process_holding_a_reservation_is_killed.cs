using Compze.DbPool._private;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.DbPool.InternalSpecifications.DbPoolMachineWideState_;

///<remarks>Internal, because only a machine-wide state of its own makes it deterministic. Through the public API, its pools would share their<br/>
/// reservations with every other pool on the machine on the same SQL layer, and the next reservation could be given a database another test<br/>
/// had just released.</remarks>
public class After_a_process_holding_a_reservation_is_killed : UniversalTestBase
{
   ///<summary>The name of the machine-wide state this specification and the other process reserve in, which nothing else reserves in: the database<br/>
   /// the other process held is then the one reserved last, which the next reservation is given first once it is released.</summary>
   internal const string StateName = "Compze.DbPool.InternalSpecifications.After_a_process_holding_a_reservation_is_killed";

   internal static readonly TimeSpan ReservationLength = TimeSpan.FromSeconds(65);
   internal const int MaximumNumberOfDatabases = 100;

   ///<summary>As long as a pool waits for a free database. Only this specification and the other process reserve in the state, so every<br/>
   /// reservation finds a database free and none waits.</summary>
   internal static readonly TimeSpan PatienceWithNoFreeDatabase = TimeSpan.FromSeconds(45);
   static readonly TimeSpan PatienceWithTheOtherProcess = TimeSpan.FromSeconds(60);

   string _databaseTheKilledProcessHeld = null!;
   string _databaseTheNextReservationGot = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _databaseTheKilledProcessHeld = await TheDatabaseAnotherProcessHeldWhenItWasKilledAsync();

      var poolId = Guid.NewGuid();
      using var state = new DbPoolMachineWideState(StateName, MaximumNumberOfDatabases, PatienceWithNoFreeDatabase);
      _databaseTheNextReservationGot = state.ReserveDatabase("the next reservation", poolId, ReservationLength).Name;
      state.ReleaseReservationsFor(poolId);
   }

   [XF] public void the_next_reservation_is_given_the_database_it_held() => _databaseTheNextReservationGot.Must().Be(_databaseTheKilledProcessHeld);

   static async Task<string> TheDatabaseAnotherProcessHeldWhenItWasKilledAsync()
   {
      var databaseFile = Path.Combine(Path.GetTempPath(), $"compze-dbpool-specification-{Guid.NewGuid()}.database");
      await using var otherProcess = ExplicitTestInAChildProcess.Start(typeof(ReservationScenariosForAChildProcess),
                                                                       nameof(ReservationScenariosForAChildProcess.reserve_a_database_and_hold_it_until_killed),
                                                                       new Dictionary<string, string> { [ReservationScenariosForAChildProcess.DatabaseFileVariable] = databaseFile });
      var waitEndsAt = DateTime.UtcNow + PatienceWithTheOtherProcess;
      while(!File.Exists(databaseFile))
      {
         if(otherProcess.HasExited) throw new InvalidOperationException($"The process that was to hold a database exited:{Environment.NewLine}{await otherProcess.OutputOnceItExitsAsync(PatienceWithTheOtherProcess)}");
         if(DateTime.UtcNow > waitEndsAt) throw new TimeoutException($"The process that was to hold a database didn't reserve one within {PatienceWithTheOtherProcess}:{Environment.NewLine}{await otherProcess.KillAndReadTheOutputAsync()}");
         await Task.Delay(20, TestContext.Current.CancellationToken);
      }

      await otherProcess.KillAsync();
      var database = await File.ReadAllTextAsync(databaseFile, TestContext.Current.CancellationToken);
      File.Delete(databaseFile);
      return database;
   }
}
