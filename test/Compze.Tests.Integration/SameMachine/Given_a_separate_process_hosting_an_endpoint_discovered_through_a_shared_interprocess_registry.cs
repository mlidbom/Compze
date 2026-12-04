using System.IO.Pipes;
using Compze.Must;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.xUnitMatrix;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.Integration.SameMachine;

///<summary>The same-machine story end to end, across REAL process boundaries: a separate OS process hosts an endpoint over named<br/>
/// pipes, both processes discover each other through a shared <see cref="InterprocessEndpointRegistry"/>, and an exactly-once<br/>
/// tommand conversation crosses in both directions — no web stack, no database server, no configuration.</summary>
public class Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry : UniversalTestBase
{
   readonly DirectoryInfo _workDirectory = null!;
   readonly InterprocessEndpointRegistry _registry = null!;
   readonly EndpointHostProcessHandle _endpointHostProcess = null!;
   readonly NamedPipeServerStream _announcementPermission;
   readonly IEndpointHost _specificationHost = null!;
   readonly ExactlyOnceEndpoint _specificationEndpoint = null!;
   readonly IThreadGate _replyTommandGate = IThreadGate.NewOpen(WaitTimeout.Seconds(1), "replyTommand");

   public Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry()
   {

      _workDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "MultiProcess", Guid.NewGuid().ToString()));
      _workDirectory.Create();
      var registryName = _workDirectory.Name;
      _registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(registryName, _workDirectory);

      _announcementPermission = EndpointHostProcessAnnouncement.OpenPermissionPipe(_workDirectory);
      _endpointHostProcess = EndpointHostProcessHandle.Start(registryName, _workDirectory, EndpointHostProcessProgram.ExactlyOnceTessagingComposition);

      _specificationHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                       ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer()),
                                                          new EnvironmentParticipatingInTheSharedRegistry(_registry));
      _specificationEndpoint = _specificationHost.RegisterEndpoint(new SpecificationEndpointDeclaration(this));
   }

   ///<summary>The current test's transport and domain-database binding, plus participation in the shared interprocess<br/>
   /// registry the endpoint host process is discovered through.</summary>
   class EnvironmentParticipatingInTheSharedRegistry : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry;
      internal EnvironmentParticipatingInTheSharedRegistry(InterprocessEndpointRegistry registry) => _registry = registry;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         endpointBuilder.ParticipateIn(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(connectionStringName: endpointBuilder.Configuration.Id.ToString()));
   }

   class SpecificationEndpointDeclaration : ExactlyOnceEndpointDeclaration<SpecificationEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "SpecificationEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("C143AAD9-E33C-4A8A-A594-E75A8A125DE0"));

      readonly Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry _specification;
      internal SpecificationEndpointDeclaration(Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TommandSentToTheEndpointHostProcess>();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((TommandSentBackToTheSpecificationProcess _) => _specification._replyTommandGate.AwaitPassThroughAsync());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _specificationHost.StartAsync();
      await _endpointHostProcess.AwaitReadyToAnnounceAsync(_announcementPermission);
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await using(_announcementPermission)
         await using(_endpointHostProcess)
         {
            await _specificationHost.DisposeAsync();
         }
      }
      finally
      {
         using(_registry) _registry.Delete();
         await DeleteWorkDirectoryRetryingWhileTheKilledProcessesFileLocksRelease();
      }
   }

   ///<summary>The killed process's memory-mapped file sections can outlive its exit by a moment, so the recursive delete retries briefly.<br/>
   /// Cleaning the OS temp directory is hygiene, not an assertion: if a lock outlasts the retries the directory is left for the OS.</summary>
   async Task DeleteWorkDirectoryRetryingWhileTheKilledProcessesFileLocksRelease()
   {
      for(var attempt = 1; attempt <= 20; attempt++)
      {
         try
         {
            _workDirectory.Delete(recursive: true);
            return;
         }
         catch(IOException)
         {
            await Task.Delay(100);
         }
      }
   }

   [PCT] public async Task a_tommand_sent_to_the_process_is_handled_there_and_its_reply_tommand_comes_back()
   {
      //The child is listening and its database is ready. This send can bind only after the child announces to the shared registry.
      try
      {
         var send = _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new TommandSentToTheEndpointHostProcess());
         send.IsCompletedSuccessfully.Must().BeFalse();
         await _announcementPermission.WriteAsync(new byte[] { 1 });
         await send;
      }
      catch(NoHandlerForTessageTypeException notDiscoveredWithinPatience)
      {
         _endpointHostProcess.ThrowDescribingTheFailureIfTheProcessHasExited();
         throw new InvalidOperationException($"The endpoint host process was not discovered within the endpoint's handler-availability patience.{Environment.NewLine}{_endpointHostProcess.ConsoleOutput}", notDiscoveredWithinPatience);
      }

      try
      {
         await _replyTommandGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
      }
      catch(Exception replyNeverArrived)
      {
         _endpointHostProcess.ThrowDescribingTheFailureIfTheProcessHasExited();
         //The tommand reached the endpoint host process (the waiting send above succeeded), so what went wrong is on ITS side -
         //its handler, its outbox, its delivery back to us - and only its console output tells that story.
         throw new InvalidOperationException($"The reply tommand never arrived, and the endpoint host process is still running.{Environment.NewLine}{_endpointHostProcess.ConsoleOutput}", replyNeverArrived);
      }
   }
}
