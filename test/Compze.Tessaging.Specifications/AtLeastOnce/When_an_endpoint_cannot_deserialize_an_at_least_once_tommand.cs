using System.Collections.Concurrent;
using System.Threading.Channels;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>An endpoint with a nontransactional handler of <see cref="OutsideStep"/> is sent a step it can't deserialize. No try can<br/>
/// mend a body it can't read.</summary>
public abstract class When_an_endpoint_cannot_deserialize_an_at_least_once_tommand : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()).Build();
   readonly Channel<int> _handled = Channel.CreateUnbounded<int>();
   readonly ConcurrentQueue<IAdministrationTevent> _administrationTevents = new();
   bool _onGivingUpRan;

   ///<summary>Passed through once by each administration tevent the endpoint's observer of every administration tevent observes.</summary>
   protected IThreadGate AdministrationTeventsGate { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(AdministrationTeventsGate));

   protected TestingEndpointHost Host { get; private set; } = null!;
   protected ExactlyOnceEndpoint Worker { get; private set; } = null!;
   protected OutsideStep TheStepItCannotDeserialize { get; } = OutsideStep.WhichNoEndpointCanDeserialize(1);

   ///<summary>The retry policy of the endpoint's handler of <see cref="OutsideStep"/>.</summary>
   protected abstract RetryPolicy RetryPolicy { get; }

   ///<summary>Whether the handler's <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/> ran.</summary>
   protected bool OnGivingUpRan => _onGivingUpRan;

   ///<summary>The kind of each administration tevent the endpoint's observer of every administration tevent observed, in order:<br/>
   /// <c>ITessageHandlingAttemptFailed</c>, <c>ITessageMarkedFailed</c>, or else the tevent's class.</summary>
   protected IReadOnlyList<string> KindsOfTheAdministrationTeventsObserved =>
      [.._administrationTevents.Select(it => it switch
      {
         ITessageHandlingAttemptFailed => nameof(ITessageHandlingAttemptFailed),
         ITessageMarkedFailed => nameof(ITessageMarkedFailed),
         _ => it.GetType().Name
      })];

   protected async Task StartAndSendTheStepItCannotDeserializeAsync()
   {
      Host = CurrentTestsEndpointHost.Create(_root);
      Worker = Host.RegisterEndpoint(new WorkerDeclaration(this));
      await Host.StartAsync();
      await SendAsync(TheStepItCannotDeserialize);
   }

   protected async Task SendAsync(OutsideStep step) => await Worker.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(step);

   protected Task<int> NextStepHandledAsync() => _handled.Reader.ReadAsync().AsTask().WaitAsync(Patience);

   protected override async Task DisposeAsyncInternal()
   {
      try { await Host.DisposeWithoutAwaitingTessagesInFlightAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   ///<summary>The handler's retry policy gives up after five minutes: the endpoint marks the step failed at its first try all the<br/>
   /// same, and handles a step sent after.</summary>
   public class whose_retry_policy_gives_up_after_five_minutes : When_an_endpoint_cannot_deserialize_an_at_least_once_tommand
   {
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(5));

      FailedTessage _theFailedStep = null!;
      string _messageOfTheFailureItWasMarkedFailedWith = null!;
      int _theStepHandledAfter;

      protected override async Task InitializeAsyncInternal()
      {
         await StartAndSendTheStepItCannotDeserializeAsync();
         _messageOfTheFailureItWasMarkedFailedWith = (await Host.AwaitHandlingFailureOfAsync<OutsideStep>(Patience)).Exception.Message;
         _theFailedStep = (await Worker.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages)).FailedTessages.Single();
         await SendAsync(new OutsideStep(2));
         _theStepHandledAfter = await NextStepHandledAsync();
      }

      [PCT] public void the_endpoint_lists_the_step_failed() => _theFailedStep.Id.Must().Be(TheStepItCannotDeserialize.Id);
      [PCT] public void after_one_failed_try() => _theFailedStep.FailedHandlingAttempts.Must().Be(1);
      [PCT] public void whose_failure_is_the_deserializations() =>
         _theFailedStep.LastFailure.ExceptionType.Must().Be(typeof(IntentionalDeserializationFailureException).GetFullNameCompilable());
      [PCT] public void the_endpoint_marks_it_failed_with_the_failure_of_its_deserialization() =>
         _messageOfTheFailureItWasMarkedFailedWith.Must().Be(IntentionalDeserializationFailureException.OfATommandNoEndpointCanDeserialize().Message);
      [PCT] public void the_endpoints_observer_of_every_administration_tevent_observes_a_failed_try_and_then_a_mark() =>
         KindsOfTheAdministrationTeventsObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
      [PCT] public void OnGivingUp_does_not_run_as_there_is_no_step_to_hand_it() => OnGivingUpRan.Must().BeFalse();
      [PCT] public void the_endpoint_handles_a_step_sent_after() => _theStepHandledAfter.Must().Be(2);
   }

   ///<summary>The handler's retry policy is <see cref="RetryPolicy.RetryForever"/>: the endpoint tries the step again, for a<br/>
   /// deployment that can read it to handle it.</summary>
   public class whose_retry_policy_retries_forever : When_an_endpoint_cannot_deserialize_an_at_least_once_tommand
   {
      protected override RetryPolicy RetryPolicy => RetryPolicy.RetryForever;

      IReadOnlyList<string> _kindsOfTheAdministrationTeventsObserved = [];

      protected override async Task InitializeAsyncInternal()
      {
         await StartAndSendTheStepItCannotDeserializeAsync();
         await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
         _kindsOfTheAdministrationTeventsObserved = KindsOfTheAdministrationTeventsObserved;
      }

      [PCT] public void the_endpoint_tries_it_again_rather_than_marking_it_failed() =>
         _kindsOfTheAdministrationTeventsObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageHandlingAttemptFailed)]);
   }

   TommandHandlerResult Handle(OutsideStep step)
   {
      _handled.Writer.TryWrite(step.Number);
      return new TommandHandlerResult();
   }

   TommandHandlerResult RecordThatOnGivingUpRan(OutsideStep _, IGivingUpContext __)
   {
      _onGivingUpRan = true;
      return new TommandHandlerResult();
   }

   async Task ObserveAdministrationTeventAsync(IAdministrationTevent tevent)
   {
      _administrationTevents.Enqueue(tevent);
      await AdministrationTeventsGate.AwaitPassThroughAsync();
   }

   sealed class WorkerDeclaration : ExactlyOnceEndpointDeclaration<WorkerDeclaration>, IEndpointIdentity
   {
      readonly When_an_endpoint_cannot_deserialize_an_at_least_once_tommand _specification;
      internal WorkerDeclaration(When_an_endpoint_cannot_deserialize_an_at_least_once_tommand specification) => _specification = specification;

      public static string Name => "StepsItCannotRead";
      public static EndpointId Id { get; } = new(Guid.Parse("8d3f6a21-4c7e-4b09-a5d2-e91f07c38b64"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand(_specification.Handle, new TommandExecutionPolicy<OutsideStep>
         {
            CancelHandlingAttemptAfter = TimeSpan.FromMinutes(2), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = _specification.RetryPolicy,
            OnGivingUp = _specification.RecordThatOnGivingUpRan
         });

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((IAdministrationTevent tevent, IScopeResolver _) => _specification.ObserveAdministrationTeventAsync(tevent));
   }
}
