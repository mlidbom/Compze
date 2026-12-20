using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Must;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Interprocess;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>An endpoint with nontransactional handlers holds an OS lock while its tommand runner runs, of the folder its<br/>
/// <see cref="ExactlyOnceEndpointBuilder.StoreTommandRunnerLocksIn"/> declares. The folder is shared by every process of the account on the<br/>
/// machine, so it must not keep a file for every endpoint that ever ran.</summary>
public class The_folder_of_the_tommand_runner_locks : UniversalTestBase
{
   const int ManyEndpoints = 10;
   readonly DirectoryInfo _folder = TestProcessDirectory.GetOrCreateSubdirectory("TommandRunnerLockFolders").CreateSubdirectory(Guid.NewGuid().ToString("N"));
   readonly List<TestingEndpointHost> _hosts = [];
   Guid _storeIdOfTheEarlierVersionsGeneration;

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var host in _hosts) await host.DisposeAsync();
      _folder.Delete(recursive: true);
   }

   [PCT] public async Task keeps_no_lock_file_once_an_endpoint_has_stopped()
   {
      var host = await StartAWorkerAsync();
      await host.DisposeAsync();
      LockFilesInTheFolder().Must().BeEmpty();
   }

   [PCT] public async Task many_endpoints_start_and_stop_at_once()
   {
      var hosts = await Task.WhenAll(1.Through(ManyEndpoints).Select(_ => StartAWorkerAsync()));
      await Task.WhenAll(hosts.Select(it => it.DisposeAsync().AsTask())).WaitAsync(TimeSpan.FromSeconds(30));
   }

   [PCT] public async Task a_start_takes_over_a_generation_an_earlier_version_of_Tessaging_left_open_on_this_machine_when_no_process_holds_its_runner_lock()
   {
      var host = await AWorkerWithAGenerationAnEarlierVersionLeftOpenAsync();
      await host.StartAsync();
   }

   [PCT] public async Task a_start_is_refused_while_a_process_holds_the_runner_lock_of_an_earlier_version_of_Tessaging_whose_generation_is_open()
   {
      var host = await AWorkerWithAGenerationAnEarlierVersionLeftOpenAsync();
      using(await IProcessLock.New(new FileInfo(Path.Combine(_folder.FullName, $"{Worker.Id}-{_storeIdOfTheEarlierVersionsGeneration:N}.lock")))
                              .TakeAsync("standing in for a process of an earlier version of Tessaging that runs the endpoint", WaitTimeout.Seconds(30)))
      {
         (await InvokingAsync(() => host.StartAsync()).Must().ThrowAsync<Exception>()).Which.ToString().Must().Contain("An earlier version of Tessaging");
      }
   }

   ///<summary>A host of a worker whose runner row holds a generation open in the lock domain of an earlier version of Tessaging on this machine,<br/>
   /// as such a version's process leaves it when it dies: the earlier domain's id in <c>lock-domain.id</c> in the folder, and the row naming it.</summary>
   async Task<TestingEndpointHost> AWorkerWithAGenerationAnEarlierVersionLeftOpenAsync()
   {
      var earlierVersionsDomain = Guid.NewGuid();
      await File.WriteAllTextAsync(Path.Combine(_folder.FullName, "lock-domain.id"), earlierVersionsDomain.ToString("D"));
      var host = CurrentTestsEndpointHost.Create();
      _hosts.Add(host);
      var endpoint = host.RegisterEndpoint(new Worker(_folder));
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      _storeIdOfTheEarlierVersionsGeneration = Guid.NewGuid();
      var machine = await TommandRunnerLockDomain.FindMachineIdAsync(CancellationToken.None);
      var ownership = new TommandRunnerOwnershipState(_storeIdOfTheEarlierVersionsGeneration, earlierVersionsDomain, Guid.NewGuid(), "an earlier version's process", machine);
      await TransactionScopeBX.ExecuteAsync(() => sql.WriteRunnerOwnershipAsync(ownership, creating: true, CancellationToken.None));
      return host;
   }

   async Task<TestingEndpointHost> StartAWorkerAsync()
   {
      var host = CurrentTestsEndpointHost.Create();
      _hosts.Add(host);
      host.RegisterEndpoint(new Worker(_folder));
      await host.StartAsync();
      return host;
   }

   string[] LockFilesInTheFolder() => [.._folder.EnumerateFiles("*.lock*", SearchOption.AllDirectories).Select(it => it.Name)];

   sealed class Worker(DirectoryInfo folderOfTheTommandRunnerLocks) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly DirectoryInfo _folderOfTheTommandRunnerLocks = folderOfTheTommandRunnerLocks;

      public static string Name => "LockFolderWorker";

      ///<summary>New in each test process, so that what a run of these specifications in another process puts in a shared folder is never this one's.</summary>
      public static EndpointId Id { get; } = new(Guid.NewGuid());

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<MyAtLeastOnceTommandHandledOutsideTheDatabase, ITommandHandlingAttempt>((_, _) => Task.FromResult(new TommandHandlerResult()),
                                                                                              new TommandExecutionPolicy<MyAtLeastOnceTommandHandledOutsideTheDatabase>
                                                                                              {
                                                                                                 HandlingAttemptTimeout = TimeSpan.FromMinutes(1), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
                                                                                              });

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.StoreTommandRunnerLocksIn(_folderOfTheTommandRunnerLocks);
   }
}
