using Compze.Contracts;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.SameMachine;
using Compze.Tests.SameMachine.EndpointHostProcess;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>A process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing, whose testing host runs an<br/>
/// exactly-once endpoint with a tommand runner in an environment of the test's own that binds the endpoint's database, the host<br/>
/// binding none: as a consumer's environment does that gives each of its endpoints a database of its own. The process's temp folder,<br/>
/// and the folder of the account running it, where the account's production endpoints keep their tommand runner locks, are the<br/>
/// specification's own.</summary>
public class When_a_testing_host_runs_an_exactly_once_endpoint_that_binds_its_own_database : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
   readonly TemporaryDirectory _itsTempFolder = new();
   readonly TemporaryDirectory _theFolderOfTheAccountRunningIt = new();

   ///<summary>Its pool reserves the database the endpoint binds, and shares it with the process.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                  ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers))
                                                                  .Build();

   EndpointHostProcessHandle? _testProcess;

   EndpointHostProcessHandle TestProcess => _testProcess._assert().NotNull();

   protected override async Task InitializeAsyncInternal()
   {
      var theEndpointsDatabase = await _rootContainer.RootResolver.Resolve<IDbPool>().DatabaseFor(EndpointHostProcessEndpointIdentity.Id.ToString()).SharedWithAnotherProcessAsync();
      _testProcess = EndpointHostProcessHandle.StartStandingInForATestProcessHostingAnEndpointThatBindsItsOwnDatabase(_itsTempFolder.Directory, _theFolderOfTheAccountRunningIt.Directory,
                                                                                                                       theEndpointsDatabase);
      using var patience = new CancellationTokenSource(Patience);
      await TestProcess.AddressOfItsStartedEndpointAsync(patience.Token);
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         if(_testProcess != null)
         {
            using var patience = new CancellationTokenSource(Patience);
            await _testProcess.EndItAsATestProcessEndsAsync(patience.Token);
            await _testProcess.DisposeAsync();
         }
         await _rootContainer.DisposeAsync();
      }
      finally
      {
         _itsTempFolder.Dispose();
         _theFolderOfTheAccountRunningIt.Dispose();
      }
   }

   DirectoryInfo TheFolderOfTheTommandRunnerLocksOfTestsInItsTempFolder => new(Path.Combine(_itsTempFolder.Directory.FullName, "Compze", "Tests", "TommandRunners"));

   DirectoryInfo TheCompzeFolderOfTheAccountRunningIt => new(Path.Combine(_theFolderOfTheAccountRunningIt.Directory.FullName, "Compze"));

   static IReadOnlyList<string> FilesIn(DirectoryInfo folder) =>
      folder.Exists ? [..folder.EnumerateFiles("*", SearchOption.AllDirectories).Select(it => Path.GetRelativePath(folder.FullName, it.FullName))] : [];

   ///<summary>A runner lock's file is named after a hash of its name, so the lock is found by the description its holder writes beside it,<br/>
   /// which names the endpoint.</summary>
   [PCT] public void the_endpoints_tommand_runner_lock_is_in_the_folder_of_the_tommand_runner_locks_of_tests_in_its_temp_folder() =>
      HolderDescriptionsIn(TheFolderOfTheTommandRunnerLocksOfTestsInItsTempFolder).Must().Satisfy(it => it.Any(description => description.Contains(EndpointHostProcessEndpointIdentity.Id.ToString(), StringComparison.Ordinal)));

   static IReadOnlyList<string> HolderDescriptionsIn(DirectoryInfo folder) =>
      folder.Exists ? [..folder.EnumerateFiles("*.holder", SearchOption.AllDirectories).Select(it => File.ReadAllText(it.FullName))] : [];

   [PCT] public void nothing_is_in_the_Compze_folder_of_the_account_running_it() =>
      FilesIn(TheCompzeFolderOfTheAccountRunningIt).Must().BeEmpty();
}
