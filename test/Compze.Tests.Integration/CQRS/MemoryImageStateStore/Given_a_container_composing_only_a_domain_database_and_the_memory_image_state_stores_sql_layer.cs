using System.Globalization;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A container that composes a domain database of the current test's persistence layer, which no memory image has used, and the memory<br/>
/// image state store's SQL layer for it, and no store: as a program that converts the tables, and knows none of the application's taggregates.</summary>
public class Given_a_container_composing_only_a_domain_database_and_the_memory_image_state_stores_sql_layer : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   long _rowsTheBatchCounted = -1;

   public Given_a_container_composing_only_a_domain_database_and_the_memory_image_state_stores_sql_layer()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDomainDatabaseWithTheMemoryImageStateStoresSqlLayer("tables-held-with-no-store-composed");
      _container = builder.Build();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await _container.RootResolver.Resolve<ITaggregateTables>().RunHoldingTheTablesAsync("a conversion knowing no taggregate classes", WaitTimeout.Zero, async (session, cancellation) =>
      {
         await using var command = session.CreateCommand();
         command.CommandText = "SELECT COUNT(*) FROM MemoryImageStateStoreTaggregate";
         _rowsTheBatchCounted = Convert.ToInt64(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture);
      });
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   [PCT] public void a_batch_holding_the_tables_counts_no_rows_in_them() => _rowsTheBatchCounted.Must().Be(0L);
}
