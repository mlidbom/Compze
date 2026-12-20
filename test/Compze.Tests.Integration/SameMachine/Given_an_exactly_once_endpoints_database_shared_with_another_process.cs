using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.TypeIdentifiers.DependencyInjection;
using static Compze.Must.MustActions;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.SameMachine;

///<summary>An exactly-once endpoint runs in one process at a time, which its process lock in its domain database enforces: once the process<br/>
/// that ran it has let go of the lock, however it did, another process starts the endpoint on the same database. The lock is never left<br/>
/// held by a database session that the process keeps in a driver pool to use again, where no other process could take it.</summary>
public class Given_an_exactly_once_endpoints_database_shared_with_another_process : UniversalTestBase
{
   static readonly TimeSpan PatienceWithAStart = TimeSpan.FromSeconds(60);

   readonly TemporaryDirectory _workDirectory = new();

   ///<summary>The root of each host that runs the endpoint in this process: its pool reserves the endpoint's database, whose tables each<br/>
   /// process that runs the endpoint creates, as production's endpoints do.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                  ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers))
                                                                  .Build();

   ///<summary>The endpoint's database: the testing host reserves it by the endpoint's id.</summary>
   IReservedDatabase TheEndpointsDatabase => _rootContainer.RootResolver.Resolve<IDbPool>().DatabaseFor(EndpointHostProcessEndpointIdentity.Id.ToString());

   ///<summary>The endpoint that the endpoint host process runs, as this process runs it: no handlers, as it runs here only to hold its lock.</summary>
   class TheEndpointInThisProcess : ExactlyOnceEndpointDeclaration<EndpointHostProcessEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TommandSentToTheEndpointHostProcess>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await _rootContainer.DisposeAsync();
      }
      finally
      {
         _workDirectory.Dispose();
      }
   }

   ///<summary>Starts the endpoint in an endpoint host process on the endpoint's database: dispose it to kill the process.</summary>
   async Task<EndpointHostProcessHandle> TheEndpointStartedInAnotherProcessAsync()
   {
      var process = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.ExactlyOnceTessagingComposition,
                                                    sharedDatabase: await TheEndpointsDatabase.SharedWithAnotherProcessAsync());
      try
      {
         using var patience = new CancellationTokenSource(PatienceWithAStart);
         await process.AddressOfItsStartedEndpointAsync(patience.Token);
         return process;
      }
      catch
      {
         await process.DisposeAsync();
         throw;
      }
   }

   ///<summary>What another process that starts the endpoint writes, once its endpoint has started: it fails to start it, and this throws,<br/>
   /// with what it wrote, if a session of this process still holds the endpoint's process lock.</summary>
   async Task<string> WhatAnotherProcessStartingTheEndpointWritesAsync()
   {
      await using var process = await TheEndpointStartedInAnotherProcessAsync();
      return process.ConsoleOutput;
   }

   public class after_the_process_that_ran_the_endpoint_died : Given_an_exactly_once_endpoints_database_shared_with_another_process
   {
      protected override async Task InitializeAsyncInternal()
      {
         var dying = await TheEndpointStartedInAnotherProcessAsync();
         await dying.DisposeAsync(); //Kills it.
      }

      [PCT] public async Task another_process_starts_the_endpoint() =>
         (await WhatAnotherProcessStartingTheEndpointWritesAsync()).Must().Contain(EndpointHostProcessProgram.EndpointStartedAt);
   }

   public class after_releasing_the_endpoints_process_lock_failed_as_it_stopped : Given_an_exactly_once_endpoints_database_shared_with_another_process
   {
      readonly TestingEndpointHost _host;
      Exception _stopFailure = null!;

      public after_releasing_the_endpoints_process_lock_failed_as_it_stopped()
      {
         _host = CurrentTestsEndpointHost.Create(_rootContainer);
         _host.RegisterEndpoint(new TheEndpointInThisProcess());
      }

      ///<summary>Disposes the host running the endpoint, which stops it, with the release of its process lock failing.</summary>
      protected override async Task InitializeAsyncInternal()
      {
         await _host.StartAsync();
         using var failedRelease = InjectedDatabaseCommandFailure.OfTheNextCommand(TheEndpointsDatabase, ReleasesAProcessLock);
         _stopFailure = (await InvokingAsync(async () => await _host.DisposeAsync()).Must().ThrowAsync<Exception>()).Which;
      }

      ///<summary>Disposing the host again, once its disposal failed, does nothing: this disposes it when starting it failed.</summary>
      protected override async Task DisposeAsyncInternal()
      {
         try
         {
            await _host.DisposeAsync();
         }
         finally
         {
            await base.DisposeAsyncInternal();
         }
      }

      ///<summary>Whether <paramref name="sql"/> is the release of a process lock, on any of the servers.</summary>
      static bool ReleasesAProcessLock(string sql) =>
         sql.ContainsOrdinal("pg_advisory_unlock(@LockKey)") || sql.ContainsOrdinal("RELEASE_LOCK(@LockName)") || sql.ContainsOrdinal("sp_releaseapplock @Resource = @LockResource");

      [PCT] public void the_stop_fails_with_what_failed_the_release() => _stopFailure.ToString().Must().Contain(InjectedDatabaseCommandFailure.MissingTable);
      [PCT] public async Task another_process_starts_the_endpoint() =>
         (await WhatAnotherProcessStartingTheEndpointWritesAsync()).Must().Contain(EndpointHostProcessProgram.EndpointStartedAt);
   }
}
