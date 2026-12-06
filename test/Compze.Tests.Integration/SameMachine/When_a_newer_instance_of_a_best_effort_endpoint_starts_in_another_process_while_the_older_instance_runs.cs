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
using Compze.Tests.Integration.Hosting;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.TypeIdentifiers.DependencyInjection;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.SameMachine;

///<summary>A best-effort endpoint runs in an endpoint host process, participating in a shared interprocess registry, when a<br/>
/// newer instance of it starts in a second endpoint host process and joins the same registry: a handover to a new process<br/>
/// that overlaps the old one. Then an endpoint of the specification's, which discovers through the registry, asks which<br/>
/// process answers.</summary>
public class When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   EndpointHostProcessHandle? _olderProcess;
   EndpointHostProcessHandle? _newerProcess;
   IEndpointHost? _askingHost;
   string _addressOfTheOlderInstance = null!;
   string _addressOfTheNewerInstance = null!;
   string _whatTheOlderInstanceStoppedOn = null!;
   IReadOnlyList<string> _addressesTheRegistryListsOnceTheOlderInstanceStopped = null!;
   string _whoAnsweredTheAskingEndpoint = null!;

   public When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs() =>
      _registry = InterprocessEndpointRegistry.OpenOrCreate(_workDirectory.Directory.Name, _workDirectory.Directory);

   protected override async Task InitializeAsyncInternal()
   {
      using var patience = new CancellationTokenSource(Patience);
      _olderProcess = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.DatabaselessComposition);
      _addressOfTheOlderInstance = await _olderProcess.AddressOfItsStartedEndpointAsync(patience.Token);

      _newerProcess = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.DatabaselessComposition);
      _addressOfTheNewerInstance = await _newerProcess.AddressOfItsStartedEndpointAsync(patience.Token);
      _whatTheOlderInstanceStoppedOn = await _olderProcess.WhatItsEndpointStoppedOnAsync(patience.Token);
      _addressesTheRegistryListsOnceTheOlderInstanceStopped = [.._registry.ServerEndpointAddresses.Select(it => it.Uri.ToString())];

      _askingHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), CurrentTestsBestEffortEnvironment.DiscoveringEndpointsThrough(_registry));
      var askingEndpoint = _askingHost.RegisterEndpoint(new AskingEndpointDeclaration());
      await _askingHost.StartAsync();
      _whoAnsweredTheAskingEndpoint = askingEndpoint.ServiceLocator.Resolve<IScopeFactory>()
                                                    .ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new TueryAskingWhichProcessAnswers()))
                                                    .AnsweredBy;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_askingHost != null) await _askingHost.DisposeAsync();
      if(_newerProcess != null) await _newerProcess.DisposeAsync();
      if(_olderProcess != null) await _olderProcess.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   [PCT] public void the_older_instance_stops_saying_that_a_newer_instance_at_the_newer_processs_address_supersedes_it() =>
      _whatTheOlderInstanceStoppedOn.Must().Contain($"a newer instance of it runs at {_addressOfTheNewerInstance}, and supersedes this one");

   [PCT] public void the_registry_lists_the_newer_instance_and_not_the_older() =>
      _addressesTheRegistryListsOnceTheOlderInstanceStopped.Must().Satisfy(it => it.Contains(_addressOfTheNewerInstance) && !it.Contains(_addressOfTheOlderInstance));

   [PCT] public void an_endpoint_that_discovers_through_the_registry_is_answered_by_the_newer_process() =>
      _whoAnsweredTheAskingEndpoint.Must().Be(EndpointHostProcessProgram.AnsweredByTheProcess(_newerProcess!.ProcessId));

   class AskingEndpointDeclaration : BestEffortEndpointDeclaration<AskingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "EndpointAskingWhichProcessAnswers";
      public static EndpointId Id { get; } = new(Guid.Parse("8e2d5a91-6c47-4f0b-b3d8-19a7e4c62f05"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TueryAskingWhichProcessAnswers>();
   }
}
