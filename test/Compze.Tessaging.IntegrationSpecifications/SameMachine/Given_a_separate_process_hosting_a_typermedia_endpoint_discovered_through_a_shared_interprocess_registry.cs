using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

///<summary>The same-machine Typermedia story end to end, across REAL process boundaries: a separate OS process hosts a<br/>
/// typermedia-serving endpoint over the specification's transport with no database anywhere in either process, both processes discover each other<br/>
/// through a shared <see cref="InterprocessEndpointRegistry"/>, and the specification's endpoint navigates the other process's<br/>
/// typermedia through its own <see cref="IRemotableTypermediaNavigator"/> — routed by its typermedia router's live reconciliation<br/>
/// against the registry, never by a configured address.</summary>
public partial class Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry : UniversalTestBase
{
   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   readonly EndpointHostProcessHandle _endpointHostProcess;
   readonly IEndpointHost _specificationHost;
   readonly BestEffortEndpoint _specificationEndpoint;

   public Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry()
   {

      var registryName = _workDirectory.Directory.Name;
      _registry = InterprocessEndpointRegistry.OpenOrCreate(registryName, _workDirectory.Directory);

      _endpointHostProcess = EndpointHostProcessHandle.Start(registryName, _workDirectory.Directory, EndpointHostProcessProgram.DatabaselessComposition);

      _specificationHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                          new SharedRegistryDiscoveryEnvironment(_registry));
      _specificationEndpoint = _specificationHost.RegisterEndpoint(new SpecificationEndpointDeclaration());
   }

   ///<summary>The current test's transport and serializers, plus discovery through the shared interprocess registry — the<br/>
   /// read side only: this endpoint navigates, it is not navigated to, so it announces nothing.</summary>
   class SharedRegistryDiscoveryEnvironment : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry;
      internal SharedRegistryDiscoveryEnvironment(InterprocessEndpointRegistry registry) => _registry = registry;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.ConfigureTransport(registrar => registrar.RegisterMatrixEndpointTransport());
         endpointBuilder.DiscoverEndpointsThrough(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {}
   }

   class SpecificationEndpointDeclaration : BestEffortEndpointDeclaration<SpecificationEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "SpecificationEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("9AEC257D-E9AB-4E50-9947-6CC0C07C7D9B"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<HostEndpointIdentityTuery>();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _specificationHost.StartAsync();
   }

   static readonly TimeSpan HostProcessStartupTimeout = TimeSpan.FromSeconds(60);

   ///<summary>The address the endpoint host process announced in the shared registry, once it has: what a pure client that finds<br/>
   /// the endpoint through the registry, as the DbPool service's client does, connects to.</summary>
   private protected EndpointAddress AwaitHostProcessAddress()
   {
      var deadline = DateTime.UtcNow + HostProcessStartupTimeout;
      while(!_registry.ServerEndpointAddresses.Any())
      {
         _endpointHostProcess.ThrowIfProcessExited();
         var timeLeft = deadline - DateTime.UtcNow;
         if(timeLeft <= TimeSpan.Zero)
            throw new TimeoutException($"The endpoint host process announced no address within {HostProcessStartupTimeout}.{Environment.NewLine}{_endpointHostProcess.ConsoleOutput}");
         _registry.AwaitPossibleMembershipChange(timeLeft, CancellationToken.None);
      }
      return _registry.ServerEndpointAddresses.Single();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _specificationHost.DisposeAsync();
      await _endpointHostProcess.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   [PCT] public void the_host_process_responds_to_the_tuery_executed_here()
   {
      //The send waits for discovery during startup. On timeout include the child process's status and console output.
      ResponderIdentity response;
      try
      {
         response = _specificationEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(
            scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new HostEndpointIdentityTuery()));
      }
      catch(NoHandlerForTypermediaTypeException discoveryTimeout)
      {
         _endpointHostProcess.ThrowIfProcessExited();
         throw new InvalidOperationException($"The endpoint host process was not discovered within the endpoint's handler-availability timeout.{Environment.NewLine}{_endpointHostProcess.ConsoleOutput}", discoveryTimeout);
      }

      response.AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);
   }
}
