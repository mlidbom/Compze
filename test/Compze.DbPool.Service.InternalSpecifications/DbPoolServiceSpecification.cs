using System.Net;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Xunit;

namespace Compze.DbPool.Service.InternalSpecifications;

///<summary>A specification of the DbPool service, which runs a service of its own on the SQL instance of the engine it runs on, under a pool<br/>
/// name of its own: so that it touches no database of another service, nor of another run of the specifications. While it runs, the pools<br/>
/// of this process reserve from it, and when it ends, it drops everything the service left on the instance.</summary>
public abstract class DbPoolServiceSpecification : UniversalTestBase
{
   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly List<DbPoolService> _otherServices = [];
   DbPoolService? _service;
   int _port;

   protected TheSqlInstance Instance { get; } = TheSqlInstance.OfTheEngineTheSpecificationRunsOn();

   ///<summary>A pool name of the specification's own, short enough that PostgreSQL keeps the whole name of the service's ownership connection,<br/>
   /// which it cuts at 63 characters: the lock's name, the machine's and the process id.</summary>
   protected string PoolName { get; } = $"spec_{Guid.NewGuid():N}"[..13];

   protected virtual int MaximumNumberOfDatabases => 100;

   protected virtual TimeSpan HowLongAPoolWaits => TimeSpan.FromSeconds(30);

   protected override async Task InitializeAsyncInternal() => await StartTheServiceAsync();

   ///<summary>Starts the specification's service, at the port it had before when it is restarted, and points the pools of this process at it.</summary>
   protected async Task StartTheServiceAsync()
   {
      _service = await DbPoolService.StartAsync(Instance.ConfigurationOwningOnlyThis(PoolName, _port, MaximumNumberOfDatabases, HowLongAPoolWaits));
      _port = _service.Address.Port;
      PointThePoolsAt(_service.Address);
   }

   protected async Task RestartTheServiceAsync()
   {
      await StopTheServiceAsync();
      await StartTheServiceAsync();
   }

   ///<summary>Stops the specification's service: nothing listens at its address until <see cref="StartTheServiceAsync"/> starts it again.</summary>
   protected async Task StopTheServiceAsync()
   {
      await _service._assert().NotNull().DisposeAsync();
      _service = null;
   }

   ///<summary>Where the specification's service listens.</summary>
   protected IPEndPoint ServiceAddress => _service._assert().NotNull().Address;

   ///<summary>Skips the specification but in one DI container's run: for a specification that waits out one of the client's patiences, in<br/>
   /// which the DI container that made the pool plays no part.</summary>
   protected static void RunsInOneDIContainersRunAlone() =>
      Assert.SkipUnless(TestEnv.DIContainer == DIContainer.Microsoft, "It waits out a patience of the DbPool client, in which the DI container plays no part: the Microsoft container's run specifies it.");

   ///<summary>Starts a service that owns no SQL instance, and returns where it listens.</summary>
   protected async Task<IPEndPoint> StartAServiceOwningNoInstanceAsync()
   {
      var service = await DbPoolService.StartAsync(new DbPoolServiceConfiguration { ListenOn = IPAddress.Loopback, Port = 0, PoolName = PoolName });
      _otherServices.Add(service);
      return service.Address;
   }

   ///<summary>Starts another service with the same pool name on the same instance.</summary>
   protected async Task StartAnotherServiceOfThePoolAsync() =>
      _otherServices.Add(await DbPoolService.StartAsync(Instance.ConfigurationOwningOnlyThis(PoolName, port: 0, MaximumNumberOfDatabases, HowLongAPoolWaits)));

   ///<summary>Points the pools of this process at the service at <paramref name="serviceAddress"/>.</summary>
   protected static void PointThePoolsAt(IPEndPoint serviceAddress) => TheProjectsDbPoolServiceSetting.PointThePoolsAt(serviceAddress.ToString());

   ///<summary>A pool in a container of its own, whose reservations last <paramref name="reservationLength"/>, two minutes when not given, and<br/>
   /// which reserves where <see cref="PointThePoolsAt"/> pointed the pools.</summary>
   protected DbPool NewPool(TimeSpan? reservationLength = null)
   {
      var container = TestEnv.DIContainer.CreateTestingContainerBuilder()
                             ._mutate(it => Instance.RegisterTheProvider(it.Registrar.DbPool(reservationLength ?? TimeSpan.FromMinutes(2))))
                             .Build();
      _containers.Add(container);
      return container.Resolve<DbPool>();
   }

   ///<summary>Disposes the pools made so far, each of which returns its databases to the service. A return the service refuses throws, and<br/>
   /// leaves no pool to return again as the specification ends.</summary>
   protected async Task ReturnThePoolsAsync()
   {
      var containers = _containers.ToList();
      _containers.Clear();
      foreach(var container in containers) await container.DisposeAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await ReturnThePoolsAsync();
      foreach(var other in _otherServices) await other.DisposeAsync();
      if(_service != null) await _service.DisposeAsync();
      TheProjectsDbPoolServiceSetting.PutBack();
      await Instance.DropEverythingOfThePoolAsync(PoolName);
   }
}
