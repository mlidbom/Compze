using System.Net;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.DbPool.Service.InternalSpecifications;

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

   ///<summary>A pool name of the specification's own, short enough that PostgreSQL keeps the whole name of the service's ownership connection,<br/>
   /// which it cuts at 63 characters: the lock's name, the machine's and the process id.</summary>
   protected string PoolName { get; } = $"spec_{Guid.NewGuid():N}"[..13];

   protected virtual int MaximumNumberOfDatabases => 100;

   protected virtual TimeSpan HowLongAPoolWaits => TimeSpan.FromSeconds(30);

   protected override async Task InitializeAsyncInternal() => await StartTheServiceAsync();

   ///<summary>Starts the specification's service, at the port it had before when it is restarted, and points the pools of this process at it.</summary>
   async Task StartTheServiceAsync()
   {
      _service = await DbPoolService.StartAsync(Instance.ConfigurationOwningOnlyThis(PoolName, _registryServerPort, MaximumNumberOfDatabases, HowLongAPoolWaits));
      _registryServerPort = _service.Address.Port;
      PointThePoolsAt(_service.Address);
   }

   protected async Task RestartTheServiceAsync()
   {
      await _service._assert().NotNull().DisposeAsync();
      await StartTheServiceAsync();
   }

   ///<summary>Starts another service with the same pool name on the same instance.</summary>
   protected async Task StartAnotherServiceOfThePoolAsync() =>
      _otherServices.Add(await DbPoolService.StartAsync(Instance.ConfigurationOwningOnlyThis(PoolName, registryServerPort: 0, MaximumNumberOfDatabases, HowLongAPoolWaits)));

   ///<summary>Points the pools of this process at the service at <paramref name="serviceAddress"/>.</summary>
   protected static void PointThePoolsAt(IPEndPoint serviceAddress) => Environment.SetEnvironmentVariable(ServiceAddressVariable, serviceAddress.ToString());

   ///<summary>The address of the specification's service, as a pool's registration names it.</summary>
   protected DbPoolServiceAddress TheServicesAddress => DbPoolServiceAddress.Parse(_service._assert().NotNull().Address.ToString());

   ///<summary>A pool in a container of its own, whose reservations last <paramref name="reservationLength"/>, two minutes when not given, and<br/>
   /// whose registration names the service at <paramref name="service"/>, or none, so that it reserves where <c>COMPOSABLE_DBPOOL_SERVICE</c> points.</summary>
   protected DbPool NewPool(TimeSpan? reservationLength = null, DbPoolServiceAddress? service = null)
   {
      var container = TestEnv.DIContainer.CreateTestingContainerBuilder()
                             ._mutate(it => Instance.RegisterTheProvider(service is null
                                                                            ? it.Registrar.DbPool(reservationLength ?? TimeSpan.FromMinutes(2))
                                                                            : it.Registrar.DbPool(reservationLength ?? TimeSpan.FromMinutes(2), service)))
                             .Build();
      _containers.Add(container);
      return container.Resolve<DbPool>();
   }

   ///<summary>Disposes the pools made so far, each of which returns its databases to the service.</summary>
   protected async Task ReturnThePoolsAsync()
   {
      foreach(var container in _containers) await container.DisposeAsync();
      _containers.Clear();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await ReturnThePoolsAsync();
      foreach(var other in _otherServices) await other.DisposeAsync();
      if(_service != null) await _service.DisposeAsync();
      Environment.SetEnvironmentVariable(ServiceAddressVariable, null);
      await Instance.DropEverythingOfThePoolAsync(PoolName);
   }
}
