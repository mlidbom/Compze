using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.AsAChildProcess;

///<summary>A consumer that installs no service runs one as a child process of its own, over its own SQL server, as it runs that server: it<br/>
/// writes the service's configuration to a file, with port 0 for the operating system to pick, names a file for the service to write its<br/>
/// address to, and keeps the service's standard input open for as long as the service should run.</summary>
public class A_service_started_as_a_child_process : DbPoolServiceSpecification
{
   readonly List<ServiceAsAChildProcess> _services = [];
   ServiceAsAChildProcess _service = null!;
   string _reserved = "";

   protected override async Task InitializeAsyncInternal()
   {
      _service = await StartAChildServiceAsync();
      _reserved = await NewPool().ConnectionStringForAsync("reserved from the child process");
   }

   ///<summary>Starts a service as a child process, owning only the instance of the engine the specification runs on, and points the pools<br/>
   /// of this process at the address it writes.</summary>
   async Task<ServiceAsAChildProcess> StartAChildServiceAsync()
   {
      var service = await ServiceAsAChildProcess.StartAsync(PoolName, Instance.ConfigurationFileOwningOnlyThis());
      _services.Add(service);
      PointThePoolsAt(service.Address);
      return service;
   }

   protected override async Task DisposeAsyncInternal()
   {
      await ReturnThePoolsAsync();
      foreach(var service in _services) await service.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void a_pool_pointed_at_the_address_it_wrote_is_given_a_database_of_its_pool() =>
      Instance.DatabaseNamed(_reserved).Must().Satisfy(it => it.StartsWith($"{PoolName}_", StringComparison.Ordinal));

   public class once_its_standard_input_is_closed : A_service_started_as_a_child_process
   {
      int _exitCode;
      SqlSession? _sessionHoldingTheLock;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await ReturnThePoolsAsync();
         _exitCode = await _service.CloseItsStandardInputAndAwaitItsExitAsync();
         _sessionHoldingTheLock = await Instance.SessionHoldingTheLockOfAsync(PoolName);
      }

      [PCT] public void it_exits_with_exit_code_0() => _exitCode.Must().Be(0);
      [PCT] public void it_has_released_its_lock_on_the_instance() => _sessionHoldingTheLock.Must().BeNull();
      [PCT] public void it_has_deleted_its_address_file() => _service.AddressFile.FullName.Must().Satisfy(path => !File.Exists(path));
   }

   public class once_it_is_killed_and_another_is_started_over_the_same_instance : A_service_started_as_a_child_process
   {
      string _reservedFromTheOther = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await ReturnThePoolsAsync();
         await _service.KillAsync();
         await StartAChildServiceAsync();
         _reservedFromTheOther = await NewPool().ConnectionStringForAsync("reserved from the other child process");
      }

      [PCT] public void a_pool_is_given_a_database_of_the_pool_by_the_other() =>
         Instance.DatabaseNamed(_reservedFromTheOther).Must().Satisfy(it => it.StartsWith($"{PoolName}_", StringComparison.Ordinal));
   }
}
