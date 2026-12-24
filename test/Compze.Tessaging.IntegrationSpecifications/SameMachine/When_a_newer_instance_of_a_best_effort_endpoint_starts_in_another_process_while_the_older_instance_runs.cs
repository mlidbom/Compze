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

///<summary>Two instances of one best-effort endpoint overlap in separate processes during handover.<br/>
/// A requester discovers the endpoint through the shared registry and identifies the responding process.</summary>
public class When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs : UniversalTestBase
{
   static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(60);

   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   EndpointHostProcessHandle? _olderProcess;
   EndpointHostProcessHandle? _newerProcess;
   IEndpointHost? _requesterHost;
   string _olderInstanceAddress = null!;
   string _newerInstanceAddress = null!;
   string _olderInstanceFailure = null!;
   IReadOnlyList<string> _addressesAfterOlderInstanceStopped = null!;
   string _respondingProcess = null!;

   public When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs() =>
      _registry = InterprocessEndpointRegistry.OpenOrCreate(_workDirectory.Directory.Name, _workDirectory.Directory);

   protected override async Task InitializeAsyncInternal()
   {
      using var processCancellation = new CancellationTokenSource(ProcessTimeout);
      _olderProcess = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.DatabaselessComposition);
      _olderInstanceAddress = await _olderProcess.AwaitEndpointAddressAsync(processCancellation.Token);

      _newerProcess = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.DatabaselessComposition);
      _newerInstanceAddress = await _newerProcess.AwaitEndpointAddressAsync(processCancellation.Token);
      _olderInstanceFailure = await _olderProcess.AwaitEndpointFailureAsync(processCancellation.Token);
      _addressesAfterOlderInstanceStopped = [.._registry.ServerEndpointAddresses.Select(it => it.Uri.ToString())];

      _requesterHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), MatrixBestEffortEnvironment.WithDiscovery(_registry));
      var requestingEndpoint = _requesterHost.RegisterEndpoint(new RequestingEndpointDeclaration());
      await _requesterHost.StartAsync();
      _respondingProcess = requestingEndpoint.ServiceLocator.Resolve<IScopeFactory>()
                                                    .ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new RespondingProcessTuery()))
                                                    .AnsweredBy;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_requesterHost != null) await _requesterHost.DisposeAsync();
      if(_newerProcess != null) await _newerProcess.DisposeAsync();
      if(_olderProcess != null) await _olderProcess.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   [PCT] public void the_older_instance_stops_saying_that_a_newer_instance_at_the_newer_processs_address_supersedes_it() =>
      _olderInstanceFailure.Must().Contain($"a newer instance of it runs at {_newerInstanceAddress}, and supersedes this one");

   [PCT] public void the_registry_lists_the_newer_instance_and_not_the_older() =>
      _addressesAfterOlderInstanceStopped.Must().Satisfy(it => it.Contains(_newerInstanceAddress) && !it.Contains(_olderInstanceAddress));

   [PCT] public void the_newer_process_responds_to_an_endpoint_that_discovers_through_the_registry() =>
      _respondingProcess.Must().Be(EndpointHostProcessProgram.FormatProcessIdentity(_newerProcess!.ProcessId));

   class RequestingEndpointDeclaration : BestEffortEndpointDeclaration<RequestingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "ProcessIdentityRequester";
      public static EndpointId Id { get; } = new(Guid.Parse("8e2d5a91-6c47-4f0b-b3d8-19a7e4c62f05"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<RespondingProcessTuery>();
   }
}
