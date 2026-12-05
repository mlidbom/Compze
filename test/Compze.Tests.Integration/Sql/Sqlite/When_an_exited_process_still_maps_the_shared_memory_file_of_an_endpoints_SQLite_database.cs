using System.IO.MemoryMappedFiles;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Sqlite.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Sql.Sqlite;

///<summary>An exactly-once endpoint on a SQLite domain database declared by its file starts in a new process right after its previous<br/>
/// process died, while the dead process's mapping of the database's shared-memory file, <c>{database}-shm</c>, outlives it for a<br/>
/// moment, as Windows lets a killed process's mapping do. Here the previous process ran in this process and stopped, and this<br/>
/// specification holds the mapping the dead process would have left.</summary>
public class When_an_exited_process_still_maps_the_shared_memory_file_of_an_endpoints_SQLite_database : UniversalTestBase
{
   static readonly TimeSpan TheMappingOutlivesItsProcessFor = TimeSpan.FromSeconds(1);
   static readonly WaitTimeout StartAndHandlingTimeout = WaitTimeout.Seconds(30);

   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-sqlite-shared-memory-file", Guid.NewGuid().ToString("N")));
   readonly IThreadGate _handledGate = IThreadGate.NewOpen(StartAndHandlingTimeout, nameof(_handledGate));
   readonly IEndpointHost _host;
   readonly ExactlyOnceEndpoint _endpoint;
   TaskStatus _theStartWhileTheMappingRemained;

   FileInfo DatabaseFile => new(Path.Combine(_folder.FullName, "Accounts.sqlite"));

   public When_an_exited_process_still_maps_the_shared_memory_file_of_an_endpoints_SQLite_database()
   {
      Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to shorten a mapped file, as SQLite shortens the shared-memory file when it opens the database.");
      _host = HostOfTheEndpoint(out _endpoint);
   }

   protected override async Task InitializeAsyncInternal()
   {
      _folder.Create();
      await using(var previousProcess = HostOfTheEndpoint(out _))
         await previousProcess.StartAsync();

      Task starting;
      using(new MappingTheDeadProcessLeft(new FileInfo(DatabaseFile.FullName + "-shm")))
      {
         //Not on this thread: the start's first use of the database blocks the thread it runs on, and this one releases the mapping.
         starting = Task.Run(StartAndSendATommandToItselfAsync);
         await Task.Delay(TheMappingOutlivesItsProcessFor);
         _theStartWhileTheMappingRemained = starting.Status;
      }

      await starting;
      await _handledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: StartAndHandlingTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      if(_folder.Exists) _folder.Delete(recursive: true);
   }

   [PCT] public void the_start_waits_while_the_mapping_remains() =>
      _theStartWhileTheMappingRemained.Must().Satisfy(status => status is not (TaskStatus.RanToCompletion or TaskStatus.Faulted or TaskStatus.Canceled));

   [PCT] public void the_endpoint_handles_a_tommand_it_sends_itself_once_the_mapping_is_gone() => _handledGate.Passed.Must().Be(1);

   async Task StartAndSendATommandToItselfAsync()
   {
      await _host.StartAsync();
      await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new RegisterAccount());
   }

   IEndpointHost HostOfTheEndpoint(out ExactlyOnceEndpoint endpoint)
   {
      var host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                             ._mutate(it => it.Registrar.CurrentTestsSerializersIfNotClonedContainer()),
                                                new EnvironmentDeclaringTheDomainDatabaseByItsFile(DatabaseFile));
      endpoint = host.RegisterEndpoint(new AccountsEndpointDeclaration(this));
      return host;
   }

   ///<summary>A view of the database's shared-memory file, mapped by a holder that holds none of SQLite's locks on it, as a dead<br/>
   /// process's lingering mapping is. The previous process's SQLite connections closed with its endpoint, and deleted the file.</summary>
   sealed class MappingTheDeadProcessLeft : IDisposable
   {
      readonly FileStream _file;
      readonly MemoryMappedFile _mapping;
      readonly MemoryMappedViewAccessor _view;

      internal MappingTheDeadProcessLeft(FileInfo sharedMemoryFile)
      {
         _file = new FileStream(sharedMemoryFile.FullName, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
         if(_file.Length == 0) _file.SetLength(32 * 1024);
         _mapping = MemoryMappedFile.CreateFromFile(_file, mapName: null, capacity: 0, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, leaveOpen: true);
         _view = _mapping.CreateViewAccessor();
      }

      public void Dispose()
      {
         _view.Dispose();
         _mapping.Dispose();
         _file.Dispose();
      }
   }

   ///<summary>The current test's transport, and the domain database declared by its file.</summary>
   class EnvironmentDeclaringTheDomainDatabaseByItsFile : IEndpointEnvironment
   {
      readonly FileInfo _databaseFile;

      internal EnvironmentDeclaringTheDomainDatabaseByItsFile(FileInfo databaseFile) => _databaseFile = databaseFile;

      public void Configure(EndpointBuilder endpointBuilder) =>
         endpointBuilder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.SqliteDomainDatabase(_databaseFile);
   }

   class AccountsEndpointDeclaration : ExactlyOnceEndpointDeclaration<AccountsEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Accounts";
      public static EndpointId Id { get; } = new(Guid.Parse("0C6F5E2B-7A41-4D8E-9B13-6E2D4A8F1C57"));

      readonly When_an_exited_process_still_maps_the_shared_memory_file_of_an_endpoints_SQLite_database _specification;
      internal AccountsEndpointDeclaration(When_an_exited_process_still_maps_the_shared_memory_file_of_an_endpoints_SQLite_database specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((RegisterAccount _, IUnitOfWorkResolver _) => _specification._handledGate.AwaitPassThroughAsync());
   }

   protected internal class RegisterAccount : Remotable.ExactlyOnce.Tommand;
}
