using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.DbPool.Service.Specifications;

///<summary>A specification of the DbPool service, which runs a service of its own on the SQL instance of the engine it runs on, under a pool<br/>
/// name of its own: so that it touches no database of another service, nor of another run of the specifications. While it runs, the pools<br/>
/// of this process reserve from it, and when it ends, it drops everything the service left on the instance.</summary>
public abstract class DbPoolServiceSpecification : UniversalTestBase
{
   const string ServiceAddressVariable = "COMPOSABLE_DBPOOL_SERVICE";

   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly List<DbPoolService> _otherServices = [];
   DbPoolService? _service;
   int _registryServerPort;

   protected TheSqlInstance Instance { get; } = TheSqlInstance.OfTheEngineTheSpecificationRunsOn();

   protected string PoolName { get; } = $"dbpool_spec_{Guid.NewGuid():N}"[..28];

   protected virtual int MaximumNumberOfDatabases => 100;

   protected virtual TimeSpan HowLongAPoolWaits => TimeSpan.FromSeconds(30);

   protected override async Task InitializeAsyncInternal() => await StartTheServiceAsync();

   ///<summary>Starts the specification's service, at the port it had before when it is restarted, and points the pools of this process at it.</summary>
   async Task StartTheServiceAsync()
   {
      _service = await DbPoolService.StartAsync(Instance.ConfigurationOwningOnlyThis(PoolName, _registryServerPort, MaximumNumberOfDatabases, HowLongAPoolWaits));
      _registryServerPort = _service.RegistryServerListensAt.Port;
      PointThePoolsAt(_service);
   }

   protected async Task RestartTheServiceAsync()
   {
      await _service._assert().NotNull().DisposeAsync();
      await StartTheServiceAsync();
   }

   ///<summary>Starts another service with the same pool name on the same instance, and points the pools of this process at it.</summary>
   protected async Task StartAnotherServiceOfThePoolAndPointThePoolsAtItAsync()
   {
      var other = await DbPoolService.StartAsync(Instance.ConfigurationOwningOnlyThis(PoolName, registryServerPort: 0, MaximumNumberOfDatabases, HowLongAPoolWaits));
      _otherServices.Add(other);
      PointThePoolsAt(other);
   }

   static void PointThePoolsAt(DbPoolService service) => Environment.SetEnvironmentVariable(ServiceAddressVariable, $"127.0.0.1:{service.RegistryServerListensAt.Port}");

   ///<summary>A pool in a container of its own, whose reservations last <paramref name="reservationLength"/>, two minutes when not given.</summary>
   protected DbPool NewPool(TimeSpan? reservationLength = null)
   {
      var container = TestEnv.DIContainer.CreateTestingContainerBuilder()
                             ._mutate(it => Instance.RegisterTheProvider(it.Registrar.DbPool(reservationLength ?? TimeSpan.FromMinutes(2))))
                             .Build();
      _containers.Add(container);
      return container.Resolve<DbPool>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in _containers) await container.DisposeAsync();
      foreach(var other in _otherServices) await other.DisposeAsync();
      if(_service != null) await _service.DisposeAsync();
      Environment.SetEnvironmentVariable(ServiceAddressVariable, null);
      await Instance.DropEverythingOfThePoolAsync(PoolName);
   }
}
