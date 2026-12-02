using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Threading.Interprocess;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.xUnitBDD;

namespace Compze.DbPool.Tests.Reservations;

public class When_a_pool_cannot_read_the_reservations
{
   [XF] public async Task it_preserves_the_reservations_and_resets_no_database()
   {
      var contenderSqlLayer = new SqlLayerForThisSpecification();
      await using var holder = PoolUsing(new SqlLayerForThisSpecification());
      await using var contender = PoolUsing(contenderSqlLayer);
      await using var releasing = PoolUsing(new SqlLayerForThisSpecification());
      var heldDatabase = holder.Resolve<DbPool>().ConnectionStringFor("already held");
      var otherPool = contender.Resolve<DbPool>();
      var poolReleasingItsReservation = releasing.Resolve<DbPool>();
      poolReleasingItsReservation.ConnectionStringFor("to be released");

      WhileTheReservationsAreUnreadable(heldDatabase, () =>
      {
         MustActions.Invoking(() => otherPool.ConnectionStringFor("new reservation")).Must().Throw<InterprocessObjectDeserializationException>();
         contenderSqlLayer.DatabasesReset.Must().BeEmpty();
         MustActions.Invoking(poolReleasingItsReservation.Dispose).Must().Throw<InterprocessObjectDeserializationException>();
      });

      otherPool.ConnectionStringFor("new reservation").Must().NotBe(heldDatabase);
   }

   static IDependencyInjectionContainer PoolUsing(IDbPoolSqlLayer sqlLayer) =>
      DIContainer.Microsoft.CreateTestingContainerBuilder()
                 ._mutate(it => it.Registrar.DbPool(TimeSpan.FromMinutes(2)).Register(Singleton.For<IDbPoolSqlLayer>().Instance(sqlLayer)))
                 .Build();

   static void WhileTheReservationsAreUnreadable(string heldDatabase, Action verifyReservationFails)
   {
      var formatVersion = heldDatabase.Split('_')[2];
      var stateName = $"{typeof(SqlLayerForThisSpecification).GetFullNameCompilable()}_{formatVersion}";
      var directory = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Compze", "SharedFiles"));
      var file = Path.Combine(directory.FullName, stateName + ".mmf");
      using var mutex = IAwaitableMutex.Global(stateName, directory);
      mutex.Update(() =>
      {
         var originalBytes = File.ReadAllBytes(file);
         byte[] unreadableReservation = [1, 0, 0, 0, 0xff]; // A MemoryPack null cannot stand for the pool's reservations.
         try
         {
            File.WriteAllBytes(file, unreadableReservation);
            verifyReservationFails();
            File.ReadAllBytes(file).Must().SequenceEqual(unreadableReservation);
         }
         finally { File.WriteAllBytes(file, originalBytes); }
      });
   }

   ///<summary>Only this specification's pools share this SQL layer's reservations. Each records every database DbPool asks it to reset.</summary>
   sealed class SqlLayerForThisSpecification : IDbPoolSqlLayer
   {
      internal List<string> DatabasesReset { get; } = [];
      public string ConnectionStringFor(DbPoolDatabase db) => db.Name;
      public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken) => DatabasesReset.Add(db.Name);
      public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => DatabasesReset.Add(db.Name);
   }
}
