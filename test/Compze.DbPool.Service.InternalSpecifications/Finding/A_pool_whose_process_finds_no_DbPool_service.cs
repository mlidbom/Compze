using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Compze.DbPool.ServiceClient;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.AcrossMachines;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Finding;

///<summary>A pool whose process looks for its DbPool service, for the first time, where none runs: it is told within a few seconds, with<br/>
/// <see cref="DbPoolServiceNotFoundException"/>, whatever a reservation would wait for a database, and the message says what it found.</summary>
public abstract class A_pool_whose_process_finds_no_DbPool_service : UniversalTestBase
{
   const string ServiceAddressVariable = "COMPOSABLE_DBPOOL_SERVICE";

   ///<summary>How long the first search for the service may take.</summary>
   static readonly TimeSpan PatienceWhileFindingTheService = TimeSpan.FromSeconds(5);

   readonly TheSqlInstance _instance = TheSqlInstance.OfTheEngineTheSpecificationRunsOn();
   IDependencyInjectionContainer? _container;

   protected DbPoolServiceNotFoundException NotFound { get; private set; } = null!;

   protected TimeSpan HowLongItTook { get; private set; }

   ///<summary>The value of <c>COMPOSABLE_DBPOOL_SERVICE</c> the pool's process looks for the service at.</summary>
   protected abstract string WhereThePoolLooks { get; }

   ///<summary>A loopback address the services of the other specifications don't listen on. The process keeps its connection to each address<br/>
   /// it looked for a service at, and a connection that found a service once waits for it as for one that restarts: at 127.0.0.1, a port<br/>
   /// an earlier specification's service had would find that connection.</summary>
   static readonly IPAddress AnAddressNoServiceOfTheSpecificationsListensOn = IPAddress.Parse("127.0.0.2");

   ///<summary>Whether the pool's registration names <see cref="WhereThePoolLooks"/>, rather than <c>COMPOSABLE_DBPOOL_SERVICE</c>.</summary>
   protected virtual bool ItsRegistrationNamesTheAddress => false;

   ///<summary>Where <c>COMPOSABLE_DBPOOL_SERVICE</c> points when the pool's registration names the address: a machine whose name doesn't<br/>
   /// resolve, so that a pool that looked there would be told that.</summary>
   const string WhereTheVariablePointsWhenTheRegistrationNamesTheAddress = "no-dbpool-service-here.invalid:7531";

   protected override async Task InitializeAsyncInternal()
   {
      Environment.SetEnvironmentVariable(ServiceAddressVariable, ItsRegistrationNamesTheAddress ? WhereTheVariablePointsWhenTheRegistrationNamesTheAddress : WhereThePoolLooks);
      _container = TestEnv.DIContainer.CreateTestingContainerBuilder()
                          ._mutate(it => _instance.RegisterTheProvider(ItsRegistrationNamesTheAddress
                                                                          ? it.Registrar.DbPool(TimeSpan.FromMinutes(2), DbPoolServiceAddress.Parse(WhereThePoolLooks))
                                                                          : it.Registrar.DbPool(TimeSpan.FromMinutes(2))))
                          .Build();
      var pool = _container.Resolve<DbPool>();
      var stopwatch = Stopwatch.StartNew();
      NotFound = (await InvokingAsync(() => pool.ConnectionStringForAsync("reserved where no service runs")).Must().ThrowAsync<DbPoolServiceNotFoundException>()).Which;
      HowLongItTook = stopwatch.Elapsed;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null) await _container.DisposeAsync();
      Environment.SetEnvironmentVariable(ServiceAddressVariable, null);
   }

   [PCT] public void the_message_says_how_to_start_a_service() => NotFound.Message.Must().Contain("compze-dbpool-service run");

   static int APortWhereNothingListens()
   {
      using var listener = new TcpListener(AnAddressNoServiceOfTheSpecificationsListensOn, 0);
      listener.Start();
      return ((IPEndPoint)listener.LocalEndpoint).Port;
   }

   public class at_a_port_where_nothing_listens : A_pool_whose_process_finds_no_DbPool_service
   {
      readonly int _portWhereNothingListens = APortWhereNothingListens();

      protected override string WhereThePoolLooks => $"{AnAddressNoServiceOfTheSpecificationsListensOn}:{_portWhereNothingListens}";

      [PCT] public void it_is_told_that_nothing_listens_there() => NotFound.Message.Must().Contain($"nothing listens at {WhereThePoolLooks}");
      [PCT] public void it_is_told_before_the_search_would_end() => HowLongItTook.Must().BeLessThan(PatienceWhileFindingTheService);
   }

   public class registered_with_the_address_of_a_port_where_nothing_listens : A_pool_whose_process_finds_no_DbPool_service
   {
      readonly int _portWhereNothingListens = APortWhereNothingListens();

      protected override string WhereThePoolLooks => $"{AnAddressNoServiceOfTheSpecificationsListensOn}:{_portWhereNothingListens}";

      protected override bool ItsRegistrationNamesTheAddress => true;

      [PCT] public void it_is_told_that_nothing_listens_at_the_address_its_registration_names_whatever_COMPOSABLE_DBPOOL_SERVICE_names() =>
         NotFound.Message.Must().Contain($"nothing listens at {WhereThePoolLooks}, which the DbPool's registration names");
   }

   public class at_a_machine_whose_name_doesnt_resolve : A_pool_whose_process_finds_no_DbPool_service
   {
      ///<summary>The top-level domain <c>.invalid</c> is reserved never to resolve (RFC 2606).</summary>
      protected override string WhereThePoolLooks => "no-dbpool-service-here.invalid:7531";

      [PCT] public void it_is_told_that_the_name_doesnt_resolve() => NotFound.Message.Must().Contain($"the machine at {WhereThePoolLooks}, which COMPOSABLE_DBPOOL_SERVICE names, doesn't resolve");
      [PCT] public void it_is_told_before_the_search_would_end() => HowLongItTook.Must().BeLessThan(PatienceWhileFindingTheService);
   }

   public class at_a_registry_server_where_no_service_announced_itself : A_pool_whose_process_finds_no_DbPool_service
   {
      EndpointRegistryServer? _registryServer;

      protected override string WhereThePoolLooks => $"{AnAddressNoServiceOfTheSpecificationsListensOn}:{_registryServer._assert().NotNull().ListensAt.Port}";

      protected override async Task InitializeAsyncInternal()
      {
         _registryServer = EndpointRegistryServer.StartListeningAt(new IPEndPoint(AnAddressNoServiceOfTheSpecificationsListensOn, 0));
         await base.InitializeAsyncInternal();
      }

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         if(_registryServer != null) await _registryServer.DisposeAsync();
      }

      [PCT] public void it_is_told_that_no_service_announced_itself_there() => NotFound.Message.Must().Contain("no DbPool service announced itself there");
      [PCT] public void it_is_told_once_the_search_ends() => HowLongItTook.Must().BeGreaterThanOrEqualTo(PatienceWhileFindingTheService - TimeSpan.FromMilliseconds(100));
   }
}
