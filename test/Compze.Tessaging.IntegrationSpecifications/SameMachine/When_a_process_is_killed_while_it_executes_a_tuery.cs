using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.TypeIdentifiers.DependencyInjection;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

///<summary>The operating system closes the connection of the process that is killed. The endpoint's next process starts only once the killed one<br/>
/// has exited.</summary>
public class When_a_process_is_killed_while_it_executes_a_tuery : UniversalTestBase
{
   static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(60);

   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   readonly IEndpointHost _callingHost;
   readonly BestEffortEndpoint _caller;
   readonly List<EndpointHostProcessHandle> _processes = [];

   public When_a_process_is_killed_while_it_executes_a_tuery()
   {
      _registry = InterprocessEndpointRegistry.OpenOrCreate(_workDirectory.Directory.Name, _workDirectory.Directory);
      _callingHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), MatrixBestEffortEnvironment.WithDiscovery(_registry));
      _caller = _callingHost.RegisterEndpoint(new CallerDeclaration());
   }

   protected override async Task InitializeAsyncInternal() => await _callingHost.StartAsync();

   protected override async Task DisposeAsyncInternal()
   {
      await _callingHost.DisposeAsync();
      foreach(var process in _processes) await process.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   async Task<EndpointHostProcessHandle> StartProcessAsync(CancellationToken cancellationToken)
   {
      var process = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.DatabaselessComposition);
      _processes.Add(process);
      await process.AwaitEndpointAddressAsync(cancellationToken);
      return process;
   }

   async Task AssertAnsweredByTheNextProcessAsync(Func<IRemotableTypermediaNavigator, ProcessKillingTuery, Task<ResponderIdentity>> call)
   {
      using var timeout = new CancellationTokenSource(ProcessTimeout);
      var killed = await StartProcessAsync(timeout.Token);
      var response = call(_caller.ServiceLocator.Resolve<IRemotableTypermediaNavigator>(), new ProcessKillingTuery(killed.ProcessId));
      await killed.WaitForExitAsync(timeout.Token);
      var next = await StartProcessAsync(timeout.Token);

      (await response.WaitAsync(timeout.Token)).AnsweredBy.Must().Be(EndpointHostProcessProgram.FormatProcessIdentity(next.ProcessId));
   }

   [PCT] public Task the_endpoints_next_process_answers_an_asynchronous_tuery() => AssertAnsweredByTheNextProcessAsync((navigator, tuery) => navigator.GetAsync(tuery));

   [PCT] public Task the_endpoints_next_process_answers_a_synchronous_tuery() => AssertAnsweredByTheNextProcessAsync((navigator, tuery) => Task.Run(() => navigator.Get(tuery)));

   class CallerDeclaration : BestEffortEndpointDeclaration<CallerDeclaration>, IEndpointIdentity
   {
      public static string Name => "KilledProcessCaller";
      public static EndpointId Id { get; } = new(Guid.Parse("946dde91-181f-4f44-9095-b59d6aabb709"));

      protected override TimeSpan? HandlerAvailabilityTimeout => ProcessTimeout; //A loaded machine may take longer than the default to start a process.
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<ProcessKillingTuery>();
   }
}
