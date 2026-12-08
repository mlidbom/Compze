using System.Diagnostics;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Interprocess;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>An endpoint with nontransactional handlers holds an OS lock, a file in this folder, while its tommand runner runs.<br/>
/// The folder is shared by every process of the account on the machine, so it must not keep a file for every endpoint that ever ran,<br/>
/// and an endpoint's stop must not wait for the other endpoints that use it.</summary>
///<remarks>Each specification has a folder of its own, which this process has never opened: so it opens the folder as a process<br/>
/// opens it when it starts its first endpoint.</remarks>
public class The_folder_of_the_tommand_runner_locks : UniversalTestBase
{
   const int ManyEndpoints = 10;
   static readonly TimeSpan WellWithinAStopsTimeLimit = TimeSpan.FromSeconds(10);
   readonly DirectoryInfo _folder = TestProcessDirectory.Subdirectory("TommandRunnerLockFolders").CreateSubdirectory(Guid.NewGuid().ToString("N"));
   readonly List<TestingEndpointHost> _hosts = [];

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var host in _hosts) await host.DisposeAsync();
      _folder.Delete(recursive: true);
   }

   [PCT] public async Task the_first_endpoint_start_in_a_process_deletes_the_files_of_a_lock_that_no_process_holds()
   {
      var lockOfAnEndpointThatIsGone = NewLockFile();
      (await IProcessLock.New(lockOfAnEndpointThatIsGone).TakeAsync("standing in for an endpoint that has stopped", WaitTimeout.Seconds(30))).Dispose();
      await StartAWorkerAsync();
      FilesStartingWith(lockOfAnEndpointThatIsGone.Name).Must().BeEmpty();
   }

   [PCT] public async Task the_first_endpoint_start_in_a_process_keeps_the_file_of_a_lock_that_a_process_holds()
   {
      var lockOfALiveEndpoint = NewLockFile();
      using(await IProcessLock.New(lockOfALiveEndpoint).TakeAsync("standing in for an endpoint that runs in another process", WaitTimeout.Seconds(30)))
      {
         await StartAWorkerAsync();
         FilesStartingWith(lockOfALiveEndpoint.Name).Must().Contain(lockOfALiveEndpoint.Name);
      }
   }

   [PCT] public async Task many_endpoints_stopping_at_once_finish_while_another_process_holds_the_lock_domain()
   {
      var hosts = await Task.WhenAll(1.Through(ManyEndpoints).Select(_ => StartAWorkerAsync()));
      Task<TimeSpan[]> stopTimes;
      using(await IProcessLock.New(new FileInfo(Path.Combine(_folder.FullName, TommandRunnerLockDomain.DomainLockFileName)))
                              .TakeAsync("standing in for another process starting an endpoint", WaitTimeout.Seconds(30)))
      {
         stopTimes = Task.WhenAll(hosts.Select(TimeTheStopOfAsync));
         //A stop that waits for the lock domain finishes once it is released below, and its time then fails the assertion.
         await ((Task)stopTimes).WaitAsync(WellWithinAStopsTimeLimit).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      }
      (await stopTimes).Must().Satisfy(it => it.All(time => time < WellWithinAStopsTimeLimit));
   }

   async Task<TestingEndpointHost> StartAWorkerAsync()
   {
      var host = CurrentTestsEndpointHost.Create();
      _hosts.Add(host);
      host.RegisterEndpoint(new Worker(_folder));
      await host.StartAsync();
      return host;
   }

   static async Task<TimeSpan> TimeTheStopOfAsync(TestingEndpointHost host)
   {
      var stopwatch = Stopwatch.StartNew();
      await host.DisposeAsync();
      return stopwatch.Elapsed;
   }

   string[] FilesStartingWith(string prefix) => [.._folder.EnumerateFiles($"{prefix}*").Select(it => it.Name)];

   ///<summary>A lock file of its own for each specification, named as an endpoint's is: <c>{endpoint id}-{store id}.lock</c>.</summary>
   FileInfo NewLockFile() => new(Path.Combine(_folder.FullName, $"{Guid.NewGuid()}-{Guid.NewGuid():N}.lock"));

   sealed class Worker(DirectoryInfo folderOfTheTommandRunnerLocks) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly DirectoryInfo _folderOfTheTommandRunnerLocks = folderOfTheTommandRunnerLocks;

      public static string Name => "LockFolderWorker";

      ///<summary>New in each test process, so that what a run of these specifications in another process puts in a shared folder is never this one's.</summary>
      public static EndpointId Id { get; } = new(Guid.NewGuid());

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<MyAtLeastOnceTommandHandledOutsideTheDatabase, ITommandAttempt>((_, _) => Task.FromResult(new TommandHandlerResult()),
                                                                                              new TommandExecutionPolicy<MyAtLeastOnceTommandHandledOutsideTheDatabase>
                                                                                              {
                                                                                                 CancelTryAfter = TimeSpan.FromMinutes(1), MaximumConcurrentTries = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
                                                                                              });

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.UseTestDirectoryForTommandRunnerLocks(_folderOfTheTommandRunnerLocks);
   }
}
