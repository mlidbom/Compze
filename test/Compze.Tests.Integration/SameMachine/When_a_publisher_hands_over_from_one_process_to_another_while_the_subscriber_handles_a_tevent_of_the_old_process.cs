using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.TypeIdentifiers.DependencyInjection;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.SameMachine;

///<summary>A publisher endpoint runs in an endpoint host process, and its subscriber here. The old process publishes tevent 1,<br/>
/// which the subscriber's handler holds, when a new process of the same publisher starts, meets the subscriber and publishes<br/>
/// tevent 2. The two processes never meet each other. Then the handler of 1 is let finish.</summary>
public class When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process : UniversalTestBase
{
   const string StartNotice = "start notice";
   static string Began(int number) => $"{number} began";
   static string Handled(int number) => $"{number} handled";
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
   static readonly TimeSpan TheChanceGivenTheNewProcesssTeventToOvertake = TimeSpan.FromSeconds(1);

   readonly TemporaryDirectory _workDirectory = new();
   readonly InterprocessEndpointRegistry _registry;
   readonly IEndpointHost _subscribersHost;
   readonly Happenings _happenings = new(Patience);
   readonly TaskCompletionSource _theHandlingOfTheOldProcesssTevent = new(TaskCreationOptions.RunContinuationsAsynchronously);
   EndpointHostProcessHandle? _oldProcess;
   EndpointHostProcessHandle? _newProcess;

   public When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process()
   {
      _registry = InterprocessEndpointRegistry.OpenOrCreate(_workDirectory.Directory.Name, _workDirectory.Directory);
      _subscribersHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), new EnvironmentParticipatingInTheSharedRegistry(_registry));
      _subscribersHost.RegisterEndpoint(new SubscriberDeclaration(this));
   }

   protected override async Task InitializeAsyncInternal()
   {
      using var patience = new CancellationTokenSource(Patience);
      await _subscribersHost.StartAsync();

      _oldProcess = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.BestEffortPublisherComposition);
      await _oldProcess.AwaitMeetingTheSpecificationsEndpointAsync(patience.Token);
      await _happenings.AwaitAsync(StartNotice);
      await _oldProcess.PublishAsync(1, patience.Token);
      await _happenings.AwaitAsync(Began(1));

      _newProcess = EndpointHostProcessHandle.Start(_workDirectory.Directory.Name, _workDirectory.Directory, EndpointHostProcessProgram.BestEffortPublisherComposition);
      await _newProcess.AwaitMeetingTheSpecificationsEndpointAsync(patience.Token);
      await _newProcess.PublishAsync(2, patience.Token);
      await _happenings.GiveTheChanceToHappenAsync(Began(2), TheChanceGivenTheNewProcesssTeventToOvertake);
      _theHandlingOfTheOldProcesssTevent.SetResult();
      await _happenings.AwaitAsync(Handled(2));
      await _happenings.AwaitAsync(StartNotice, times: 2);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _theHandlingOfTheOldProcesssTevent.TrySetResult();
      await _subscribersHost.DisposeAsync();
      if(_newProcess != null) await _newProcess.DisposeAsync();
      if(_oldProcess != null) await _oldProcess.DisposeAsync();
      _registry.Dispose();
      _workDirectory.Dispose();
   }

   [PCT] public void the_subscriber_handles_the_old_processs_tevent_to_the_end_before_it_begins_the_new_processs_tevent() =>
      _happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.IndexOf(Began(2)));

   [PCT] public void the_start_notice_handler_runs_for_the_new_process_only_after_the_old_processs_tevent_is_handled() =>
      _happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.LastIndexOf(StartNotice));

   ///<summary>The current test's transport and serializers, plus participation in the shared interprocess registry, which the<br/>
   /// endpoint host processes discover the subscriber through.</summary>
   sealed class EnvironmentParticipatingInTheSharedRegistry(InterprocessEndpointRegistry registry) : IEndpointEnvironment
   {
      readonly InterprocessEndpointRegistry _registry = registry;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         endpointBuilder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
         endpointBuilder.ParticipateIn(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {}
   }

   ///<summary>The subscriber: it records each start of delivery from the publisher, and each tevent it handles, holding the<br/>
   /// handling of tevent 1 until the specification lets it finish.</summary>
   sealed class SubscriberDeclaration(When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process specification)
      : BestEffortEndpointDeclaration<SpecificationProcessEndpointIdentity>
   {
      readonly When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<TommandSentToTheEndpointHostProcess>();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery((TueryTheSpecificationProcessAnswers _) => new AnswerToTheTueryAskedByTheSpecificationProcess(answeredBy: SpecificationProcessEndpointIdentity.Name));

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent(async (IEndpointHostProcessTevent.NumberPublished it, IUnitOfWorkResolver _) =>
         {
            _specification._happenings.Add(Began(it.Number));
            if(it.Number == 1) await _specification._theHandlingOfTheOldProcesssTevent.Task.WaitAsync(Patience);
            _specification._happenings.Add(Handled(it.Number));
         });

      protected override void Declare(BestEffortEndpointBuilder endpoint) =>
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(EndpointHostProcessEndpointIdentity.Id, (_, _) =>
         {
            _specification._happenings.Add(StartNotice);
            return Task.CompletedTask;
         });
   }
}
