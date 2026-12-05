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

namespace Compze.Tests.Integration.SameMachine;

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
                                                          new EnvironmentDiscoveringThroughTheSharedRegistry(_registry));
      _specificationEndpoint = _specificationHost.RegisterEndpoint(new SpecificationEndpointDeclaration());
   }

   ///<summary>The current test's transport and serializers, plus discovery through the shared interprocess registry — the<br/>
   /// read side only: this endpoint navigates, it is not navigated to, so it announces nothing.</summary>
   class EnvironmentDiscoveringThroughTheSharedRegistry : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry;
      internal EnvironmentDiscoveringThroughTheSharedRegistry(InterprocessEndpointRegistry registry) => _registry = registry;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         endpointBuilder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
         endpointBuilder.DiscoverEndpointsThrough(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {}
   }

   class SpecificationEndpointDeclaration : BestEffortEndpointDeclaration<SpecificationEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "SpecificationEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("9AEC257D-E9AB-4E50-9947-6CC0C07C7D9B"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TueryAskedByTheSpecificationProcess>();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _specificationHost.StartAsync();
   }

   static readonly TimeSpan PatienceWithTheStartOfTheEndpointHostProcess = TimeSpan.FromSeconds(60);

   ///<summary>The address the endpoint host process announced in the shared registry, once it has: what a pure client that finds<br/>
   /// the endpoint through the registry, as the DbPool service's client does, connects to.</summary>
   private protected EndpointAddress AddressTheEndpointHostProcessAnnounced()
   {
      var deadline = DateTime.UtcNow + PatienceWithTheStartOfTheEndpointHostProcess;
      while(!_registry.ServerEndpointAddresses.Any())
      {
         _endpointHostProcess.ThrowDescribingTheFailureIfTheProcessHasExited();
         var timeLeft = deadline - DateTime.UtcNow;
         if(timeLeft <= TimeSpan.Zero)
            throw new TimeoutException($"The endpoint host process announced no address within {PatienceWithTheStartOfTheEndpointHostProcess}.{Environment.NewLine}{_endpointHostProcess.ConsoleOutput}");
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

   [PCT] public void a_tuery_executed_here_is_answered_there()
   {
      //The navigation is a waiting send: no route exists for the tuery's type until this endpoint's reconciliation discovers
      //the endpoint host process - which is still starting up - and the send waits that discovery out within the endpoint's
      //handler-availability patience. (The hand-rolled retry-on-no-handler loop this replaced is exactly the pattern waiting
      //sends exist to dissolve.) The catch only enriches an exhausted wait with the process's fate and console output - the
      //diagnosis a cross-process failure needs - and rethrows.
      AnswerToTheTueryAskedByTheSpecificationProcess answer;
      try
      {
         answer = _specificationEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(
            scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new TueryAskedByTheSpecificationProcess()));
      }
      catch(NoHandlerForTypermediaTypeException notDiscoveredWithinPatience)
      {
         _endpointHostProcess.ThrowDescribingTheFailureIfTheProcessHasExited();
         throw new InvalidOperationException($"The endpoint host process was not discovered within the endpoint's handler-availability patience.{Environment.NewLine}{_endpointHostProcess.ConsoleOutput}", notDiscoveredWithinPatience);
      }

      answer.AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);
   }
}
