using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Interprocess;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>An endpoint with nontransactional handlers holds an OS lock, a file in this folder, while its tommand runner runs.<br/>
/// The folder is shared by every process of the account on the machine, so it must not keep a file for every endpoint that ever ran.</summary>
public class The_folder_of_the_tommand_runner_locks : UniversalTestBase
{
   ///<summary>Where the testing host has its endpoints take their tommand runner locks.</summary>
   static readonly DirectoryInfo Folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TommandRunners"));
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()).Build();
   TestingEndpointHost? _host;

   protected override async Task DisposeAsyncInternal()
   {
      try { if(_host != null) await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   [PCT] public async Task holds_no_file_of_an_endpoint_once_it_has_stopped()
   {
      await StartTheWorkerAsync();
      FilesStartingWith($"{Worker.Id}-").Must().NotBeEmpty();
      await StopTheWorkerAsync();
      FilesStartingWith($"{Worker.Id}-").Must().BeEmpty();
   }

   [PCT] public async Task loses_the_files_of_a_lock_that_no_process_holds_as_an_endpoint_starts()
   {
      var lockOfAnEndpointThatIsGone = NewLockFile();
      (await IProcessLock.New(lockOfAnEndpointThatIsGone).TakeAsync("standing in for an endpoint whose process has died", WaitTimeout.Seconds(30))).Dispose();
      await StartTheWorkerAsync();
      FilesStartingWith(lockOfAnEndpointThatIsGone.Name).Must().BeEmpty();
   }

   [PCT] public async Task keeps_the_file_of_a_lock_that_a_process_holds_as_an_endpoint_starts()
   {
      var lockOfALiveEndpoint = NewLockFile();
      using(await IProcessLock.New(lockOfALiveEndpoint).TakeAsync("standing in for an endpoint that runs in another process", WaitTimeout.Seconds(30)))
      {
         await StartTheWorkerAsync();
         FilesStartingWith(lockOfALiveEndpoint.Name).Must().Contain(lockOfALiveEndpoint.Name);
      }
      await StopTheWorkerAsync();
   }

   async Task StartTheWorkerAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_root);
      _host.RegisterEndpoint(new Worker());
      await _host.StartAsync();
   }

   async Task StopTheWorkerAsync()
   {
      await _host!.DisposeAsync();
      _host = null;
   }

   static string[] FilesStartingWith(string prefix) => [..Folder.EnumerateFiles($"{prefix}*").Select(it => it.Name)];

   ///<summary>A lock file of its own for each specification, named as an endpoint's is: <c>{endpoint id}-{store id}.lock</c>.</summary>
   static FileInfo NewLockFile() => new(Path.Combine(Folder.FullName, $"{Guid.NewGuid()}-{Guid.NewGuid():N}.lock"));

   sealed class Worker : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      public static string Name => "LockFolderWorker";

      ///<summary>New in each test process, so that what a run of these specifications in another process puts in the shared folder is never this one's.</summary>
      public static EndpointId Id { get; } = new(Guid.NewGuid());

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<OutsideStep, ITommandAttempt>((_, _) => Task.FromResult(new TommandHandlerResult()), new TommandExecutionPolicy<OutsideStep>
         {
            CancelTryAfter = TimeSpan.FromMinutes(1), MaximumConcurrentTries = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
         });
   }
}
