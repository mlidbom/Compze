using System.IO.Pipes;
using Compze.Must;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.DependencyInjection;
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
using System.Collections.Concurrent;
using Compze.Tessaging;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Testing;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.SameMachine;

///<summary>The same-machine story end to end, across REAL process boundaries: a separate OS process hosts an endpoint over named<br/>
/// pipes, both processes discover each other through a shared <see cref="InterprocessEndpointRegistry"/>, and an exactly-once<br/>
/// tommand conversation crosses in both directions — no web stack, no configuration. Each process keeps its endpoint's tables in a<br/>
/// database the specification's pool reserves.</summary>
public partial class Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry : UniversalTestBase
{
   //The parent needs its database during startup, the 90-second outside-work scenario and shutdown.
   static readonly TimeSpan ParentDatabaseReservation = TimeSpan.FromMinutes(3);
   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   readonly IDependencyInjectionContainer _root;
   readonly IEndpointHost _specificationHost;
   readonly ExactlyOnceEndpoint _specificationEndpoint;
   readonly ConcurrentQueue<TessageId> _publishedDeadlines = new();
   readonly TaskCompletionSource _deadlineHandled = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IThreadGate _replyTommandGate = IThreadGate.NewOpen(WaitTimeout.Seconds(1), "replyTommand");

   public Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry()
   {

      var registryName = _workDirectory.Directory.Name;
      _registry = InterprocessEndpointRegistry.OpenOrCreate(registryName, _workDirectory.Directory);

      //The test databases on a root that outlives the endpoint, as their packages say: the endpoint's process lock is released after its
      //container's disposal, on a session the pool opened.
      _root = TestEnv.DIContainer.CreateTestingContainerBuilder()._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer(ParentDatabaseReservation)).Build();
      _specificationHost = EndpointHost.Production.Create(() => _root.CreateCloneContainerBuilder(), new EnvironmentParticipatingInTheSharedRegistry(_registry));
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
         endpointBuilder.ConfigureTransport(registrar => registrar.CurrentTestsEndpointTransport());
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

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IDeadlineTevent.Elapsed deadline, IUnitOfWorkResolver scope) =>
            scope.OnCommittedSuccessfully(() =>
            {
               _specification._publishedDeadlines.Enqueue(deadline.Id);
               _specification._deadlineHandled.TrySetResult();
            }));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((TommandSentBackToTheSpecificationProcess _) => _specification._replyTommandGate.AwaitPassThroughAsync());
   }

   protected override Task InitializeAsyncInternal() => _specificationHost.StartAsync();

   ///<summary>The reservation of the database that each endpoint host process this specification starts keeps its endpoint's tables in,<br/>
   /// which the specification's pool shares, and the process's own pool joins: the same one for every process, as a replacement takes over<br/>
   /// what the process it replaces left behind.</summary>
   Task<DbPool.SharedReservation> TheEndpointHostProcessesDatabaseAsync() =>
      _root.RootResolver.Resolve<DbPool.IDbPool>().DatabaseFor("endpoint host process").SharedWithAnotherProcessAsync();

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await _specificationHost.DisposeAsync();
         await _root.DisposeAsync();
      }
      finally
      {
         _registry.Dispose();
         _workDirectory.Dispose();
      }
   }

   [PCT] public async Task an_interrupted_outside_step_recovers_on_its_original_lock_domain_and_a_clean_stop_allows_a_different_domain()
   {
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
      var originalAccount = _workDirectory.Directory.CreateSubdirectory("original-account");
      var differentAccount = _workDirectory.Directory.CreateSubdirectory("different-account");
      var step = new ExternalStepInTheHostProcess();
      var database = await TheEndpointHostProcessesDatabaseAsync();
      using var receipt = new NamedPipeServerStream(step.ReceiptPipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      await using(var first = StartWorker(originalAccount))
      {
         await first.AwaitOutsideWorkerStartupAsync(timeout.Token);
         await _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(step);
         (await ReadTryAsync(receipt)).Must().Be((1, 0));
      } //Kill the worker before returning the receipt.
      receipt.Disconnect();

      await using(var refused = StartWorker(differentAccount))
      {
         (await refused.WaitForExitAsync(timeout.Token)).Must().Be(1);
         refused.ConsoleOutput.Must().Contain("unclosed tommand runner generation");
         refused.ConsoleOutput.Must().Contain("original machine-local directory");
      }

      await using(var recovered = StartWorker(originalAccount))
      {
         await recovered.AwaitOutsideWorkerStartupAsync(timeout.Token);
         (await ReadTryAsync(receipt)).Must().Be((2, 1));
         await receipt.WriteAsync(new byte[] { 1 }, timeout.Token);
         await _replyTommandGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
         await recovered.StopOutsideWorkCleanlyAsync(timeout.Token);
      }

      await using var successor = StartWorker(differentAccount);
      await successor.AwaitOutsideWorkerStartupAsync(timeout.Token);
      var next = new ExternalStepInTheHostProcess();
      using var nextReceipt = new NamedPipeServerStream(next.ReceiptPipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      await _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(next);
      (await ReadTryAsync(nextReceipt)).Must().Be((1, 0));
      await nextReceipt.WriteAsync(new byte[] { 1 }, timeout.Token);
      await _replyTommandGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));

      EndpointHostProcessHandle StartWorker(DirectoryInfo account) =>
         EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.OutsideWorkComposition, account, database);

      async Task<(int Number, int Previous)> ReadTryAsync(NamedPipeServerStream pipe)
      {
         await pipe.WaitForConnectionAsync(timeout.Token);
         var tries = new byte[sizeof(int) * 2];
         await pipe.ReadExactlyAsync(tries, timeout.Token);
         return (BitConverter.ToInt32(tries, 0), BitConverter.ToInt32(tries, sizeof(int)));
      }
   }

   [PCT] public async Task a_publisher_killed_during_scheduled_publication_is_replaced_and_the_original_tevent_commits_once()
   {
      var deadline = new ScheduledDeadline();
      var database = await TheEndpointHostProcessesDatabaseAsync();
      using var timeout = new CancellationTokenSource();
      using var gate = new NamedPipeServerStream(deadline.PublicationGateName, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      await using(var permission = EndpointHostProcessAnnouncement.OpenPermissionPipe(_workDirectory.Directory))
      await using(var publisher = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.ExactlyOnceWithDelayedAnnouncement, sharedDatabase: database))
      {
         await publisher.AwaitReadyToAnnounceAsync(permission);
         await permission.WriteAsync(new byte[] { 1 });
         //A round trip establishes the child's knowledge of the subscriber before scheduling.
         await _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new TommandSentToTheEndpointHostProcess());
         await _replyTommandGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
         timeout.CancelAfter(TimeSpan.FromSeconds(60));
         await _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new ScheduleDeadline(deadline));
         await publisher.AwaitWhileItRunsAsync(gate.WaitForConnectionAsync(timeout.Token), "enter the publication gate", timeout.Token);
      }
      gate.Disconnect();
      _publishedDeadlines.ToArray().Must().BeEmpty();

      await using var replacement = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.ExactlyOnceTessagingComposition, sharedDatabase: database);
      await replacement.AwaitWhileItRunsAsync(gate.WaitForConnectionAsync(timeout.Token), "enter the publication gate as the replacement", timeout.Token);
      await gate.WriteAsync(new byte[] { 1 }, timeout.Token);
      await replacement.AwaitWhileItRunsAsync(_deadlineHandled.Task.WaitAsync(timeout.Token), "deliver the published deadline to the specification", timeout.Token);
      _publishedDeadlines.ToArray().Must().SequenceEqual([deadline.Id]);
   }

   [PCT] public async Task a_tommand_sent_to_the_process_is_handled_there_and_its_reply_tommand_comes_back()
   {
      await using var permission = EndpointHostProcessAnnouncement.OpenPermissionPipe(_workDirectory.Directory);
      await using var child = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.ExactlyOnceWithDelayedAnnouncement,
                                                              sharedDatabase: await TheEndpointHostProcessesDatabaseAsync());
      await child.AwaitReadyToAnnounceAsync(permission);
      //The child is listening and its database is ready. This send can bind only after the child announces to the shared registry.
      try
      {
         var send = _specificationEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new TommandSentToTheEndpointHostProcess());
         send.IsCompletedSuccessfully.Must().BeFalse();
         await permission.WriteAsync(new byte[] { 1 });
         await send;
      }
      catch(NoHandlerForTessageTypeException notDiscoveredWithinPatience)
      {
         child.ThrowDescribingTheFailureIfTheProcessHasExited();
         throw new InvalidOperationException($"The endpoint host process was not discovered within the endpoint's handler-availability patience.{Environment.NewLine}{child.ConsoleOutput}", notDiscoveredWithinPatience);
      }

      try
      {
         await _replyTommandGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
      }
      catch(Exception replyNeverArrived)
      {
         child.ThrowDescribingTheFailureIfTheProcessHasExited();
         //The tommand reached the endpoint host process (the waiting send above succeeded), so what went wrong is on ITS side -
         //its handler, its outbox, its delivery back to us - and only its console output tells that story.
         throw new InvalidOperationException($"The reply tommand never arrived, and the endpoint host process is still running.{Environment.NewLine}{child.ConsoleOutput}", replyNeverArrived);
      }
   }
}
